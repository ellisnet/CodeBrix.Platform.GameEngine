using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.WebGpu.Native;
using SilverAssertions;
using Xunit;
using Gltf = CodeBrix.Graphics3D.Gltf2.Schema2;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>A graphics device without a window, and what the tests of the 3D scene draw with it.</summary>
internal sealed class TestGraphics : IDisposable
{
    public const int Size = 64;

    public TestGraphics()
    {
        bool created = GraphicsContext.TryCreate(null, out GraphicsContext context, out string reason);
        Assert.SkipUnless(created, "This machine has no usable graphics adapter: " + reason);
        Context = context;
    }

    public GraphicsContext Context { get; }

    /// <summary>Draws one picture of a scene and reads it.</summary>
    public Picture Draw(GameScene3D scene, float seconds = 1f / 60f, int width = Size, int height = Size)
    {
        using HeadlessRenderTarget target = Context.CreateHeadlessTarget(width, height, TextureFormat.RGBA8Unorm);
        using (GraphicsFrame frame = Context.BeginFrame())
        {
            scene.Render(frame, target.View, seconds);
            frame.Submit();
        }

        var picture = new Picture(target.ReadRgba(), width);
        Context.TakeErrors().Should().BeEmpty();
        return picture;
    }

    /// <summary>Loses the device as a driver does: everything made with it is useless from now on.</summary>
    public void Lose() => WebGpu.DeviceDestroy(Context.Device);

    public void Dispose() => Context.Dispose();

    /// <summary>A box that stands on the ground, one metre each way, and glows in its own colour so that it needs no light.</summary>
    public static ModelSource Box(Vector3 color, string name = "box") => ModelSource.Create(name, graphics =>
    {
        var geometry = new ModelGeometry();
        geometry.AddPost(0f, 1f, 0.7f, 0.7f, 4, Vector3.Zero);
        return geometry.ToModel(graphics, name, color);
    });

    /// <summary>A box with the clips "idle", "walk" and "jump", half a second each, that lift it by 0, 1 and 2 metres.</summary>
    public static ModelSource Dancer(params string[] clips) => ModelSource.FromStream("dancer", () =>
    {
        Gltf.ModelRoot root = Gltf.ModelRoot.CreateModel();
        Gltf.Material material = Gltf.Toolkit.WithPBRMetallicRoughness(root.CreateMaterial("skin"));
        Gltf.MeshPrimitive primitive = root.CreateMesh("body").CreatePrimitive();
        Gltf.Toolkit.WithVertexAccessor(primitive, "POSITION", new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY });
        Gltf.Toolkit.WithVertexAccessor(primitive, "NORMAL", new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ });
        Gltf.Toolkit.WithIndicesAccessor(primitive, Gltf.PrimitiveType.TRIANGLES, new[] { 0, 1, 2 });
        Gltf.Toolkit.WithMaterial(primitive, material);
        Gltf.Node node = root.UseScene(0).CreateNode("body");
        node.Mesh = root.LogicalMeshes[0];
        for (int index = 0; index < clips.Length; index++)
        {
            Vector3 lift = new(0f, index, 0f);
            root.CreateAnimation(clips[index]).CreateTranslationChannel(node, new Dictionary<float, Vector3> { [0f] = lift, [0.5f] = lift });
        }

        return new MemoryStream(root.WriteGLB().ToArray());
    });
}

/// <summary>A finished picture.</summary>
internal sealed record Picture(byte[] Pixels, int Width)
{
    public (int R, int G, int B) this[int x, int y]
    {
        get
        {
            int at = ((y * Width) + x) * 4;
            return (Pixels[at], Pixels[at + 1], Pixels[at + 2]);
        }
    }

    public (int R, int G, int B) Middle => this[Width / 2, Width / 2];
}

/// <summary>A scene a test can look into. Without a light and a sky of its own it is black.</summary>
internal sealed class TestScene : GameScene3D
{
    public TestScene(bool isDark = true)
    {
        PictureScale.IsAdaptive = false;
        Camera.Position = new Vector3(0f, 0.5f, -4f);
        Camera.Target = new Vector3(0f, 0.5f, 0f);
        if (isDark)
        {
            ShowsSky = false;
            Bloom = null;
            Lighting.LightIntensity = 0f;
            Lighting.EnvironmentIntensity = 0f;
            SunShadows.IsEnabled = false;
        }
    }

    public int Loads { get; private set; }

    public int Unloads { get; private set; }

    public List<string> Calls { get; } = [];

    public List<float> Seconds { get; } = [];

    public Action<float>? Updating { get; set; }

    public Action? Preparing { get; set; }

    public Action? Loading { get; set; }

    public int LightsWhileDrawing { get; private set; } = -1;

    public int ModelsDrawn { get; private set; }

    public ModelRenderer? Renderer { get; private set; }

    protected override void OnLoad(GraphicsContext graphics)
    {
        Loads++;
        Loading?.Invoke();
    }

    protected override void OnUnload() => Unloads++;

    protected override void OnUpdate(float seconds)
    {
        Calls.Add("update");
        Seconds.Add(seconds);
        Updating?.Invoke(seconds);
    }

    protected override void OnPrepare(GraphicsFrame frame, float seconds)
    {
        Calls.Add("prepare");
        Preparing?.Invoke();
    }

    protected override void OnDrawFirst(RenderPass pass)
    {
        Calls.Add("first");
        LightsWhileDrawing = Lighting.LocalLights.Count;
    }

    protected override void OnDrawModels(ModelRenderer models)
    {
        Calls.Add("models");
        Renderer = models;
    }

    protected override void OnDrawBlended(RenderPass pass)
    {
        Calls.Add("blended");
        ModelsDrawn = Renderer!.LastInstanceCount;
    }
}

/// <summary>The files of a game, in the memory.</summary>
internal sealed class TestFiles : IGameFileSource, IDisposable
{
    private readonly IGameFileSource _before = GameFiles.Source;
    private readonly Dictionary<string, byte[]> _files = [];

    public TestFiles() => GameFiles.Source = this;

    public Dictionary<string, int> Opened { get; } = [];

    public TestFiles Add(string name, byte[] file)
    {
        _files[name] = file;
        return this;
    }

    public TestFiles Add(string name, string text) => Add(name, Encoding.UTF8.GetBytes(text));

    public bool Exists(string name) => _files.ContainsKey(name);

    public Stream OpenRead(string name)
    {
        Opened[name] = Opened.GetValueOrDefault(name) + 1;
        return _files.TryGetValue(name, out byte[]? file) ? new MemoryStream(file) : throw new FileNotFoundException("No file.", name);
    }

    public void Dispose() => GameFiles.Source = _before;
}
