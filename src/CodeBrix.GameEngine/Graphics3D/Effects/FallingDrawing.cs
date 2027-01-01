using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.WebGpu.Native;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>What rain and snow tell the drawing about themselves.</summary>
internal struct FallingLook
{
    public bool IsSnow;
    public int Count;
    public float Strength;
    public Vector3 Velocity;
    public float Width;
    public float StreakSeconds;
    public float Opacity;
    public Vector3 Color;
    public float Radius;
    public float Sway;
    public float? GroundHeight;
    public float SplashSize;
    public int Seed;
}

/// <summary>Draws rain or snow around the camera: one draw, and one more for the splashes of the rain.</summary>
internal sealed class FallingDrawing
{
    private const int Boxes = 3;
    private const int MostLights = 4;
    private const float SplashSeconds = 0.28f;

    private readonly Dictionary<TargetFormats, (GpuRenderPipeline Falling, GpuRenderPipeline Splash)> _pipelines = [];
    private GraphicsContext? _graphics;
    private GpuShader? _shader;
    private GpuBindGroupLayout? _layout;
    private GpuBuffer? _uniforms;
    private GpuBindGroup? _group;
    private int _slotSize;
    private int _slots;
    private int _slot;
    private long _frame = -1;
    private double _fallenX;
    private double _fallenY;
    private double _fallenZ;
    private double _sway;
    private double _splashes;

    public void Load(GraphicsContext graphics)
    {
        _graphics = graphics;
        _shader = graphics.CreateShader(FallingShader.Source, "weather");
        _layout = graphics.CreateBindGroupLayout(
            "weather", BindingLayoutEntry.Uniform(0, ShaderStage.Vertex | ShaderStage.Fragment, true, (ulong)Unsafe.SizeOf<Globals>()));
        uint alignment = Math.Max(256u, graphics.Limits.MinUniformBufferOffsetAlignment);
        _slotSize = (int)((((uint)Unsafe.SizeOf<Globals>() + alignment - 1) / alignment) * alignment);
        CreateUniforms(4);
    }

    public void Unload()
    {
        foreach ((GpuRenderPipeline falling, GpuRenderPipeline splash) in _pipelines.Values)
        {
            falling.Dispose();
            splash.Dispose();
        }

        _pipelines.Clear();
        _group?.Dispose();
        _uniforms?.Dispose();
        _layout?.Dispose();
        _shader?.Dispose();
        _group = null;
        _uniforms = null;
        _layout = null;
        _shader = null;
        _graphics = null;
        _frame = -1;
    }

    public void Update(Vector3 velocity, float seconds)
    {
        // Added up and not worked out from the time, so that a change of the wind moves nothing to another place.
        _fallenX += velocity.X * (double)seconds;
        _fallenY += velocity.Y * (double)seconds;
        _fallenZ += velocity.Z * (double)seconds;
        _sway += seconds * 0.35;
        _splashes += seconds / SplashSeconds;
    }

    public void Draw(RenderPass pass, Camera camera, SceneLighting lighting, in FallingLook look)
    {
        float falling = look.Count * look.Strength;
        if (_graphics is null || _uniforms is null || !(falling >= 1f) || look.Opacity <= 0f || camera.IsDegenerate || !EffectMath.IsPlace(camera.Position))
            return;

        if (pass.Frame.Id != _frame)
        {
            _frame = pass.Frame.Id;
            _slot = 0;
        }

        if (_slot == _slots)
            CreateUniforms(_slots * 2);
        RenderTargetView target = pass.Target;
        Globals globals = CreateGlobals(camera, lighting, look, target, falling);
        uint offset = (uint)(_slot * _slotSize);
        _uniforms.WriteValue(in globals, offset);
        _slot++;

        (GpuRenderPipeline fallingPipeline, GpuRenderPipeline splashPipeline) = PipelinesOf(target.Formats);
        ReadOnlySpan<uint> offsets = [offset];
        if (look.GroundHeight is not null && look.SplashSize > 0f && falling >= 4f)
        {
            pass.SetPipeline(splashPipeline);
            pass.SetBindGroup(0, _group!, offsets);
            pass.Draw(6, (uint)(falling / 4f) + 1);
        }

        pass.SetPipeline(fallingPipeline);
        pass.SetBindGroup(0, _group!, offsets);
        pass.Draw(6, (uint)Math.Min(look.Count, (int)MathF.Ceiling(falling)));
    }

    private Globals CreateGlobals(Camera camera, SceneLighting lighting, in FallingLook look, RenderTargetView target, float falling)
    {
        Matrix4x4 view = camera.ViewMatrix;
        view.Translation = Vector3.Zero;
        Matrix4x4 projection = camera.GetProjectionMatrix(target.AspectRatio);
        bool isFlat = projection.M44 > 0.5f;
        Vector3 position = camera.Position;
        float smallest = look.Radius * 2f / (2.3f * 2.3f);
        float splashBox = MathF.Min(look.Radius * 2f, 36f);
        float ground = look.GroundHeight ?? 0f;
        var globals = new Globals
        {
            ViewProjection = view * projection,
            Velocity = new Vector4(look.Velocity, look.StreakSeconds),
            Shape = new Vector4(look.Width, look.IsSnow ? 1f : 0f, look.Opacity, falling),
            View = new Vector4(smallest, 2f / (MathF.Max(projection.M22, 1e-4f) * Math.Max(target.Height, 1)), isFlat ? 1f : 0f, NeedsEncoding(target.ColorFormat) ? 1f : 0f),
            Color = new Vector4(look.Color, unchecked((uint)look.Seed) % 65521u),
            Motion = new Vector4((float)(_sway % 16.0), look.Sway, (float)(_splashes % 1024.0), look.SplashSize),
            Ground = new Vector4(Part(position.X, splashBox), ground - position.Y, Part(position.Z, splashBox), splashBox),
        };

        float size = smallest;
        for (int box = 0; box < Boxes; box++, size *= 2.3f)
        {
            globals.Travel[box] = new Vector4(Eighths(_fallenX, size), Eighths(_fallenY, size), Eighths(_fallenZ, size), 0f);
            globals.Camera[box] = new Vector4(Part(position.X, size), Part(position.Y, size), Part(position.Z, size), 0f);
        }

        SetLights(ref globals, camera, lighting);
        return globals;
    }

    // The light from everywhere, and the local lights that matter most to the view.
    private static void SetLights(ref Globals globals, Camera camera, SceneLighting? lighting)
    {
        if (lighting is null)
        {
            globals.Light = new Vector4(1f, 1f, 1f, 0f);
            return;
        }

        Color4 ambient = lighting.AmbientColor;
        Color4 sun = lighting.LightColor;
        float part = EffectMath.Positive(lighting.LightIntensity) * 0.3f;
        float exposure = EffectMath.Positive(lighting.Exposure);
        Span<float> best = stackalloc float[MostLights];
        best.Clear();
        int count = 0;
        List<LocalLight> lights = lighting.LocalLights;
        for (int index = 0; index < lights.Count; index++)
        {
            LocalLight light = lights[index];
            float importance = light.Importance(camera.Position);
            if (!(importance > 0f) || (count == MostLights && importance <= best[count - 1]))
                continue;

            int at = count < MostLights ? count++ : count - 1;
            for (; at > 0 && best[at - 1] < importance; at--)
            {
                best[at] = best[at - 1];
                globals.LightPlace[at] = globals.LightPlace[at - 1];
                globals.LightColor[at] = globals.LightColor[at - 1];
            }

            // A spotlight counts as a weak lamp: its cone is not worth its cost here.
            float share = (light is SpotLight ? 0.05f : 0.6f) * exposure;
            best[at] = importance;
            globals.LightPlace[at] = new Vector4(light.Position - camera.Position, MathF.Min(light.Range, 1e4f));
            globals.LightColor[at] = new Vector4(light.Radiance * share, 0f);
        }

        Vector3 around = EffectMath.Color(new Vector3(ambient.R, ambient.G, ambient.B) + (new Vector3(sun.R, sun.G, sun.B) * part));
        globals.Light = new Vector4(around * exposure, count);
    }

    private (GpuRenderPipeline Falling, GpuRenderPipeline Splash) PipelinesOf(TargetFormats formats)
    {
        if (_pipelines.TryGetValue(formats, out (GpuRenderPipeline, GpuRenderPipeline) pipelines))
            return pipelines;

        pipelines = (Build(formats, "vs_falling"), Build(formats, "vs_splash"));
        _pipelines.Add(formats, pipelines);
        return pipelines;
    }

    private GpuRenderPipeline Build(TargetFormats formats, string entry)
    {
        RenderPipelineBuilder builder = _graphics!.CreateRenderPipeline(_shader!)
            .WithLabel("weather")
            .WithVertexEntry(entry)
            .WithFragmentEntry("fs_main")
            .WithColorTarget(formats.Color, BlendPreset.PremultipliedAlpha)
            .WithBindGroupLayouts(_layout!)
            .WithSampleCount(formats.SampleCount);
        if (formats.HasDepth)
            builder.WithDepth(formats.Depth, DepthPreset.ReadOnly);
        return builder.Build();
    }

    private void CreateUniforms(int slots)
    {
        // What was recorded already keeps the old buffer alive until it is submitted.
        _group?.Dispose();
        _uniforms?.Dispose();
        _slots = slots;
        _slot = 0;
        _uniforms = _graphics!.CreateBuffer((ulong)(slots * _slotSize), BufferUsage.Uniform | BufferUsage.CopyDst, "weather");
        _group = _graphics.CreateBindGroup(_layout!, "weather", BindingEntry.ForBuffer(0, _uniforms, 0, (ulong)Unsafe.SizeOf<Globals>()));
    }

    private static bool NeedsEncoding(TextureFormat format) =>
        format is TextureFormat.RGBA8Unorm or TextureFormat.BGRA8Unorm or TextureFormat.RGB10A2Unorm;

    private static float Part(double value, double size)
    {
        double part = value / size;
        return (float)(part - Math.Floor(part));
    }

    private static float Eighths(double value, double size)
    {
        double boxes = value / (size * 8.0);
        return (float)((boxes - Math.Floor(boxes)) * 8.0);
    }

    [InlineArray(Boxes)]
    private struct ForBoxes
    {
        private Vector4 _first;
    }

    [InlineArray(MostLights)]
    private struct ForLights
    {
        private Vector4 _first;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Globals
    {
        public Matrix4x4 ViewProjection;
        public Vector4 Velocity;
        public Vector4 Shape;
        public Vector4 View;
        public Vector4 Color;
        public Vector4 Light;
        public Vector4 Motion;
        public Vector4 Ground;
        public ForBoxes Travel;
        public ForBoxes Camera;
        public ForLights LightPlace;
        public ForLights LightColor;
    }
}
