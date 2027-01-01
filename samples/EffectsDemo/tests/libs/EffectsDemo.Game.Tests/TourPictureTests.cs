using System;
using System.IO;
using System.Linq;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.WebGpu.Native;
using EffectsDemo.Game.Play;
using EffectsDemo.Game.Scene;
using EffectsDemo.Game.Settings;
using EffectsDemo.Game.Tour;
using SilverAssertions;
using Xunit;

namespace EffectsDemo.Game.Tests;

/// <summary>
/// Draws every picture of the tour without a window. Set EFFECTSDEMO_PICTURES to a folder to keep them as PNG files.
/// </summary>
public class TourPictureTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void The_scene_draws_every_picture_of_the_tour()
    {
        //Arrange
        if (!GraphicsContext.TryCreate(new GraphicsContextOptions(), out GraphicsContext graphics, out string reason))
            Assert.Skip(reason);
        string folder = Environment.GetEnvironmentVariable("EFFECTSDEMO_PICTURES");
        string only = Environment.GetEnvironmentVariable("EFFECTSDEMO_ONLY") ?? "";
        using (graphics)
        {
            int errors = 0;
            graphics.UncapturedError += _ => errors++;
            (int width, int height) = folder is null ? (320, 180) : (1280, 720);
            using HeadlessRenderTarget shown = graphics.CreateHeadlessTarget(width, height, TextureFormat.RGBA8UnormSrgb, false);

            for (int number = 0; number < TourPlan.Steps.Count; number++)
            {
                TourStep step = TourPlan.Steps[number];
                if (!step.Title.Contains(only, StringComparison.Ordinal))
                    continue;
                var feed = new StepFeed<DemoState>();
                var scene = new EffectsScene(feed);
                scene.PictureScale.IsAdaptive = false;
                var camera = new CameraRig(step.View, DemoPlace.Of(step.Settings.LookAt));
                int bursts = 0;
                int sparks = 0;
                WetLog log = WetLog.None;
                scene.Load(graphics);

                //Act
                float until = folder is null ? 0.5f : 7f;
                float logFrom = until - WetLog.Seconds - 0.4f;
                for (float time = 0f; time < until; time += Frame)
                {
                    DemoSettings settings = step.SettingsAt(time);
                    camera.Step(Frame, settings.Orbits, DemoPlace.Of(settings.LookAt));
                    bursts = step.BurstsEvery > 0f ? (int)((time + 0.2f) / step.BurstsEvery) : 0;
                    sparks = step.SparksEvery > 0f ? (int)((time + 1.5f) / step.SparksEvery) : 0;
                    // The picture is taken just after the bang.
                    log = log.After(Frame);
                    if (step.WetLogAt > 0f && !log.IsThere && log.Laid == 0)
                        log = time >= logFrom ? log.Lay().After(MathF.Max(0f, -logFrom)) : log;
                    feed.Show(new DemoState(settings, camera.View, camera.Target, sparks, bursts, log));
                    using GraphicsFrame frame = graphics.BeginFrame();
                    scene.Render(frame, shown.View, Frame);
                    frame.Submit();
                    graphics.Poll(false);
                }

                //Assert
                byte[] pixels = shown.ReadRgba();
                pixels.Distinct().Count().Should().BeGreaterThan(40, step.Title);
                errors.Should().Be(0, step.Title);
                if (folder is not null)
                    shown.SaveAsPng(Path.Combine(folder, $"{number + 1:00}.png"));
                scene.Unload(graphics);
            }
        }
    }
}
