using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.WebGpu.Native;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>Draws explosions: one draw for the fire and the smoke, and one for all sparks.</summary>
internal sealed class SparkDrawing
{
    private const uint Puffs = 42;

    private readonly Dictionary<TargetFormats, (GpuRenderPipeline Puffs, GpuRenderPipeline Sparks)> _pipelines = [];
    private GraphicsContext? _graphics;
    private GpuShader? _shader;
    private GpuBindGroupLayout? _layout;
    private GpuBuffer? _uniforms;
    private GpuBindGroup? _group;
    private int _slotSize;
    private int _slots;
    private int _slot;
    private long _frame = -1;

    public void Load(GraphicsContext graphics)
    {
        _graphics = graphics;
        _shader = graphics.CreateShader(SparkShader.Source, "sparks");
        _layout = graphics.CreateBindGroupLayout(
            "sparks", BindingLayoutEntry.Uniform(0, ShaderStage.Vertex | ShaderStage.Fragment, true, (ulong)Unsafe.SizeOf<Globals>()));
        uint alignment = Math.Max(256u, graphics.Limits.MinUniformBufferOffsetAlignment);
        _slotSize = (int)((((uint)Unsafe.SizeOf<Globals>() + alignment - 1) / alignment) * alignment);
        CreateUniforms(4);
    }

    public void Unload()
    {
        foreach ((GpuRenderPipeline puffs, GpuRenderPipeline sparks) in _pipelines.Values)
        {
            puffs.Dispose();
            sparks.Dispose();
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

    public void Draw(RenderPass pass, Camera camera, in SparkExplosion explosion, float strength, float? ground, int seed)
    {
        if (_graphics is null || _uniforms is null || camera.IsDegenerate || !EffectMath.IsPlace(camera.Position))
            return;

        if (pass.Frame.Id != _frame)
        {
            _frame = pass.Frame.Id;
            _slot = 0;
        }

        if (_slot == _slots)
            CreateUniforms(_slots * 2);
        RenderTargetView target = pass.Target;
        Globals globals = CreateGlobals(camera, explosion, target, strength, ground, seed);
        uint offset = (uint)(_slot * _slotSize);
        _uniforms.WriteValue(in globals, offset);
        _slot++;

        (GpuRenderPipeline puffs, GpuRenderPipeline sparks) = PipelinesOf(target.Formats);
        ReadOnlySpan<uint> offsets = [offset];
        if (explosion.Fireball > 0f && explosion.Age < SparkExplosion.FireballSeconds)
        {
            pass.SetPipeline(puffs);
            pass.SetBindGroup(0, _group!, offsets);
            pass.Draw(6, Puffs);
        }

        if (explosion.Count > 0 && explosion.SparkSize > 0f && explosion.Brightness > 0f)
        {
            pass.SetPipeline(sparks);
            pass.SetBindGroup(0, _group!, offsets);
            pass.Draw(6, (uint)explosion.Count);
        }
    }

    private static Globals CreateGlobals(Camera camera, in SparkExplosion explosion, RenderTargetView target, float strength, float? ground, int seed)
    {
        Matrix4x4 view = camera.ViewMatrix;
        view.Translation = Vector3.Zero;
        Matrix4x4 projection = camera.GetProjectionMatrix(target.AspectRatio);
        bool isFlat = projection.M44 > 0.5f;
        uint own = unchecked((uint)seed + ((uint)explosion.Number * 977u)) % 65521u;
        float groundHeight = ground is { } height && float.IsFinite(height) ? Math.Clamp(height, -1e9f, 1e9f) - camera.Position.Y : -1e9f;
        return new Globals
        {
            ViewProjection = view * projection,
            Place = new Vector4(explosion.Place - camera.Position, explosion.Age),
            Way = new Vector4(explosion.Reach, explosion.Force, explosion.HangSeconds, explosion.RiseSpeed),
            Play = new Vector4(explosion.Swirl, explosion.Sway, explosion.Twinkle, explosion.FloatingPart),
            Spark = new Vector4(explosion.LifetimeMin, explosion.LifetimeMax, explosion.SparkSize, explosion.Brightness),
            Hot = new Vector4(explosion.HotColor, own),
            Color = new Vector4(explosion.Color, explosion.Fireball),
            Cold = new Vector4(explosion.EndColor, explosion.Size),
            Blown = new Vector4(explosion.Blown, groundHeight),
            View = new Vector4(
                2f / (MathF.Max(projection.M22, 1e-4f) * Math.Max(target.Height, 1)), isFlat ? 1f : 0f, NeedsEncoding(target.ColorFormat) ? 1f : 0f, strength),
        };
    }

    private (GpuRenderPipeline Puffs, GpuRenderPipeline Sparks) PipelinesOf(TargetFormats formats)
    {
        if (_pipelines.TryGetValue(formats, out (GpuRenderPipeline, GpuRenderPipeline) pipelines))
            return pipelines;

        pipelines = (Build(formats, "vs_puff"), Build(formats, "vs_spark"));
        _pipelines.Add(formats, pipelines);
        return pipelines;
    }

    private GpuRenderPipeline Build(TargetFormats formats, string entry)
    {
        // Light is added, and smoke hides: both are in one blending, by the alpha of what is drawn.
        RenderPipelineBuilder builder = _graphics!.CreateRenderPipeline(_shader!)
            .WithLabel("sparks")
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
        _uniforms = _graphics!.CreateBuffer((ulong)(slots * _slotSize), BufferUsage.Uniform | BufferUsage.CopyDst, "sparks");
        _group = _graphics.CreateBindGroup(_layout!, "sparks", BindingEntry.ForBuffer(0, _uniforms, 0, (ulong)Unsafe.SizeOf<Globals>()));
    }

    private static bool NeedsEncoding(TextureFormat format) =>
        format is TextureFormat.RGBA8Unorm or TextureFormat.BGRA8Unorm or TextureFormat.RGB10A2Unorm;

    [StructLayout(LayoutKind.Sequential)]
    private struct Globals
    {
        public Matrix4x4 ViewProjection;
        public Vector4 Place;
        public Vector4 Way;
        public Vector4 Play;
        public Vector4 Spark;
        public Vector4 Hot;
        public Vector4 Color;
        public Vector4 Cold;
        public Vector4 Blown;
        public Vector4 View;
    }
}
