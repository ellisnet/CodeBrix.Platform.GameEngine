using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.WebGpu.Native;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>Draws one effect over black, the way a scene does, and reads the linear colours of the picture.</summary>
internal sealed class EffectStage : IDisposable
{
    public const int Size = 96;

    private readonly Half[] _pixels = new Half[Size * Size * 4];
    private HeadlessRenderTarget _target = null!;

    public EffectStage()
    {
        NewDevice();
    }

    public GraphicsContext Graphics { get; private set; } = null!;

    public string? Error { get; private set; }

    public Color4 Background { get; set; } = Color4.Black;

    public Camera Camera { get; } = new() { Position = new Vector3(0f, 1f, 6f), Target = new Vector3(0f, 1f, 0f), FarPlane = 200f };

    public SceneLighting Lighting { get; } = new();

    /// <summary>Throws the device away and makes a new one, as after a lost device.</summary>
    public void NewDevice()
    {
        Graphics?.Dispose();
        bool created = GraphicsContext.TryCreate(new GraphicsContextOptions(), out GraphicsContext graphics, out string reason);
        Assert.SkipUnless(created, "This machine has no usable graphics adapter: " + reason);
        Graphics = graphics;
        Graphics.UncapturedError += error => Error = error.ToString();
        _target = Graphics.CreateHeadlessTarget(Size, Size, TextureFormat.RGBA16Float);
    }

    /// <summary>Draws pictures of an effect, and keeps the last.</summary>
    public EffectStage Draw(SceneEffect effect, int pictures = 1, float seconds = 1f / 60f)
    {
        for (int picture = 0; picture < pictures; picture++)
        {
            using GraphicsFrame frame = Graphics.BeginFrame();
            effect.Update(frame, Camera, seconds);
            Lighting.LocalLights.Clear();
            Lighting.LocalLights.AddRange(effect.Lights);
            using (RenderPass pass = frame.BeginRenderPass(_target.View, Background))
                effect.Draw(pass, Camera, Lighting);
            frame.Submit();
        }

        _target.ReadPixels(System.Runtime.InteropServices.MemoryMarshal.AsBytes(_pixels.AsSpan()));
        Error.Should().BeNull();
        return this;
    }

    /// <summary>The sum of the light in the whole picture, above the background.</summary>
    public float Light()
    {
        Vector3 sum = Sum(0, 0, Size, Size);
        return sum.X + sum.Y + sum.Z;
    }

    /// <summary>The mean colour of a part of the picture.</summary>
    public Vector3 Mean(int left, int top, int width, int height) => Sum(left, top, width, height) / (width * height);

    /// <summary>The mean colour around a place in the scene.</summary>
    public Vector3 MeanAt(Vector3 place, int around = 3)
    {
        Vector3 screen = Camera.WorldToScreen(place, Size, Size);
        return Mean((int)screen.X - around, (int)screen.Y - around, (around * 2) + 1, (around * 2) + 1);
    }

    public Half[] Copy() => (Half[])_pixels.Clone();

    public void Dispose() => Graphics?.Dispose();

    private Vector3 Sum(int left, int top, int width, int height)
    {
        Vector3 sum = Vector3.Zero;
        for (int y = Math.Max(top, 0); y < Math.Min(top + height, Size); y++)
        {
            for (int x = Math.Max(left, 0); x < Math.Min(left + width, Size); x++)
            {
                int at = ((y * Size) + x) * 4;
                sum += new Vector3((float)_pixels[at], (float)_pixels[at + 1], (float)_pixels[at + 2]);
            }
        }

        float.IsFinite(sum.X + sum.Y + sum.Z).Should().BeTrue();
        return sum - (new Vector3(Background.R, Background.G, Background.B) * width * height);
    }
}
