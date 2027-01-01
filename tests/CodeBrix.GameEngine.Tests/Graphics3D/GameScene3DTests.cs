using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="GameScene3D"/> on a real graphics device. Skipped on a machine without one.</summary>
public class GameScene3DTests
{
    /// <summary>An effect that only writes down what happens to it.</summary>
    private sealed class TestEffect(params LocalLight[] lights) : SceneEffect
    {
        public List<string> Calls { get; } = [];

        public int LightsSeen { get; private set; }

        public float LastSeconds { get; private set; } = -1f;

        public Action? Drawing { get; set; }

        public override IReadOnlyList<LocalLight> Lights => lights;

        protected override void OnLoad(GraphicsContext graphics) => Calls.Add("load");

        protected override void OnUnload() => Calls.Add("unload");

        public override void Update(GraphicsFrame frame, Camera camera, float seconds)
        {
            Calls.Add("update");
            LastSeconds = seconds;
        }

        public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting)
        {
            Calls.Add("draw");
            LightsSeen = lighting.LocalLights.Count;
            Drawing?.Invoke();
        }
    }

    private sealed class TestOverlay(Action<GfxCanvas> draw) : ISceneOverlay
    {
        public void Draw(GfxCanvas canvas, GfxSize size) => draw(canvas);
    }

    private static PointLight Lamp(float x = 0f) => new(new Vector3(x, 1f, -2f), Color4.White, 5f, 10f);

    private static SceneObject GlowBox() => new(TestGraphics.Box(Vector3.One));

    [Fact]
    public void a_thing_is_drawn_into_the_middle_of_the_picture()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Objects.Add(GlowBox());
        scene.Load(gpu.Context);

        //Act
        Picture picture = gpu.Draw(scene);

        //Assert
        picture.Middle.R.Should().BeGreaterThan(150);
        picture[2, 2].Should().Be((0, 0, 0));
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void everything_happens_in_the_promised_order()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Load(gpu.Context);

        //Act
        gpu.Draw(scene);

        //Assert
        scene.Calls.Should().Equal("update", "prepare", "first", "models", "blended");
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void everything_the_scene_was_told_comes_back_after_the_device_was_lost()
    {
        //Arrange
        var effect = new TestEffect(Lamp());
        var scene = new TestScene(isDark: false) { Sky = new ProceduralSkyOptions { SunGlow = 0f } };
        scene.PictureScale.Highest = 0.5f;
        scene.AddEffect(effect);
        var box = GlowBox();
        var dancer = new Character3D(TestGraphics.Dancer("idle", "walk")) { Position = new Vector3(1f, 0f, 0f), Speed = 2f };
        scene.Objects.AddRange([box, dancer]);
        Picture before;
        ModelInstance instance;
        using (var gpu = new TestGraphics())
        {
            scene.Load(gpu.Context);
            before = gpu.Draw(scene);
            instance = box.Instance!;

            //Act
            gpu.Lose();
            scene.Unload(gpu.Context);
        }

        scene.IsLoaded.Should().BeFalse();
        box.Instance.Should().BeNull();
        scene.Lighting.Environment.Should().BeNull();
        using var next = new TestGraphics();
        scene.Load(next.Context);
        Picture after = next.Draw(scene, 0f);

        //Assert
        after.Pixels.Should().Equal(before.Pixels);
        box.Instance.Should().NotBeNull().And.NotBeSameAs(instance);
        dancer.PlayingClip.Should().Be("walk");
        scene.Lighting.Environment.Should().NotBeNull();
        scene.Lighting.LocalLights.Should().BeEmpty();
        effect.Calls.Should().Equal("load", "update", "draw", "unload", "load", "update", "draw");
        scene.Loads.Should().Be(2);
        scene.Unloads.Should().Be(1);
        scene.Unload(next.Context);
    }

    [Fact]
    public void a_scene_that_is_unloaded_leaves_nothing_on_the_device()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene(isDark: false) { Sky = new ProceduralSkyOptions() };
        scene.Objects.AddRange([GlowBox(), new Character3D(TestGraphics.Dancer("idle"))]);
        scene.Load(gpu.Context);
        gpu.Draw(scene);
        scene.Unload(gpu.Context);
        int before = gpu.Context.LiveResourceCount;

        //Act
        for (int time = 0; time < 3; time++)
        {
            scene.Load(gpu.Context);
            gpu.Draw(scene);
            scene.Unload(gpu.Context);
        }

        //Assert
        gpu.Context.LiveResourceCount.Should().Be(before);
    }

    [Fact]
    public void a_scene_that_went_to_another_device_is_not_unloaded_by_the_old_one()
    {
        //Arrange
        using var first = new TestGraphics();
        using var second = new TestGraphics();
        var scene = new TestScene();
        scene.Objects.Add(GlowBox());
        scene.Load(first.Context);

        //Act
        scene.Load(second.Context);
        scene.Unload(first.Context);
        Picture old = first.Draw(scene);
        Picture picture = second.Draw(scene);

        //Assert
        scene.IsLoaded.Should().BeTrue();
        scene.Calls.Should().HaveCount(5);
        old.Middle.R.Should().Be(0);
        picture.Middle.R.Should().BeGreaterThan(150);
        scene.Unload(second.Context);
    }

    [Fact]
    public void a_scene_whose_loading_failed_is_not_half_loaded()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene { Loading = () => throw new InvalidOperationException("no") };
        scene.AddEffect(new TestEffect());

        //Act
        Action load = () => scene.Load(gpu.Context);

        //Assert
        load.Should().Throw<InvalidOperationException>().WithMessage("no");
        scene.IsLoaded.Should().BeFalse();
        scene.Effects[0].IsLoaded.Should().BeFalse();
        gpu.Draw(scene).Middle.R.Should().Be(0);
    }

    [Fact]
    public void the_lights_of_the_effects_are_there_while_a_picture_is_drawn_and_never_twice()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        PointLight own = Lamp();
        PointLight shared = Lamp(1f);
        scene.Lighting.LocalLights.Add(own);
        var first = new TestEffect(own, shared);
        var second = new TestEffect(shared, Lamp(2f));
        var off = new TestEffect(Lamp(3f)) { IsEnabled = false };
        scene.AddEffect(first);
        scene.AddEffect(second);
        scene.AddEffect(off);
        scene.AddEffect(first);
        scene.Load(gpu.Context);

        //Act
        for (int picture = 0; picture < 3; picture++)
            gpu.Draw(scene);

        //Assert
        scene.LightsWhileDrawing.Should().Be(3);
        second.LightsSeen.Should().Be(3);
        scene.Lighting.LocalLights.Should().Equal(own);
        scene.Renderer!.LastLocalLightCount.Should().Be(3);
        off.Calls.Should().Equal("load");
        first.Calls.Should().HaveCount(7);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void an_effect_that_fails_leaves_neither_its_lights_nor_an_open_renderer()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Objects.Add(GlowBox());
        var effect = new TestEffect(Lamp()) { Drawing = () => throw new InvalidOperationException("no") };
        scene.AddEffect(effect);
        scene.Load(gpu.Context);

        //Act
        Action draw = () => gpu.Draw(scene);
        draw.Should().Throw<InvalidOperationException>().WithMessage("no");
        effect.Drawing = null;
        Picture next = gpu.Draw(scene);

        //Assert
        scene.Lighting.LocalLights.Should().BeEmpty();
        next.Middle.R.Should().BeGreaterThan(150);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void an_effect_can_come_and_go_while_the_scene_is_shown()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        var effect = new TestEffect();
        scene.Load(gpu.Context);

        //Act
        scene.AddEffect(effect);
        gpu.Draw(scene);
        bool isRemoved = scene.RemoveEffect(effect);
        gpu.Draw(scene);

        //Assert
        isRemoved.Should().BeTrue();
        scene.RemoveEffect(effect).Should().BeFalse();
        effect.Calls.Should().Equal("load", "update", "draw", "unload");
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void time_stands_still_in_a_pause_and_the_picture_is_still_drawn()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var effect = new TestEffect();
        var scene = new TestScene();
        scene.AddEffect(effect);
        scene.Objects.Add(GlowBox());
        scene.Load(gpu.Context);
        gpu.Draw(scene, 0.05f);

        //Act
        scene.Updating = _ => scene.IsPaused = true;
        gpu.Draw(scene, 0.05f);
        float pausedByTheGame = effect.LastSeconds;
        Picture picture = gpu.Draw(scene, 0.05f);

        //Assert
        scene.Time.Should().Be(0.05f);
        pausedByTheGame.Should().Be(0f);
        scene.Seconds.Should().Equal(0.05f, 0.05f, 0f);
        picture.Middle.R.Should().BeGreaterThan(150);
        scene.Unload(gpu.Context);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-3f, 0f)]
    [InlineData(float.NaN, 0f)]
    [InlineData(5f, 0.1f)]
    public void a_strange_time_between_two_pictures_does_no_harm(float seconds, float expected)
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Load(gpu.Context);

        //Act
        gpu.Draw(scene, seconds);

        //Assert
        scene.Time.Should().Be(expected);
        scene.Seconds.Should().Equal(expected);
        scene.Unload(gpu.Context);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void a_smaller_picture_fills_the_view_and_the_view_may_change_its_size(int samples)
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene { Samples = samples, BackColor = Color4.White, ToneMapping = ToneMapOperator.Clamp };
        scene.PictureScale.Highest = 0.5f;
        scene.Load(gpu.Context);

        //Act
        Picture first = gpu.Draw(scene);
        Picture second = gpu.Draw(scene, 0.01f, 33, 1);

        //Assert
        first[0, 0].Should().Be((255, 255, 255));
        first[63, 63].Should().Be((255, 255, 255));
        second[32, 0].Should().Be((255, 255, 255));
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void the_sky_is_drawn_and_can_be_changed_and_switched_off()
    {
        //Arrange
        using var gpu = new TestGraphics();
        static ProceduralSkyOptions Plain(Color4 color) => new() { ZenithColor = color, HorizonColor = color, GroundColor = color, SunGlow = 0f };
        var scene = new TestScene(isDark: false) { Sky = Plain(new Color4(0.5f, 0f, 0f)), Bloom = null };
        scene.Load(gpu.Context);

        //Act
        Picture red = gpu.Draw(scene);
        scene.Sky = Plain(new Color4(0f, 0.5f, 0f));
        Picture green = gpu.Draw(scene);
        scene.ShowsSky = false;
        Picture none = gpu.Draw(scene);
        scene.Sky = null;
        gpu.Draw(scene);

        //Assert
        red.Middle.R.Should().BeGreaterThan(red.Middle.G + 60);
        green.Middle.G.Should().BeGreaterThan(green.Middle.R + 60);
        none.Middle.Should().Be((0, 0, 0));
        scene.Lighting.Environment.Should().BeNull();
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void the_box_of_the_shadows_goes_with_the_camera_in_whole_metres()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.SunShadows.IsEnabled = true;
        scene.SunShadows.Reach = 10f;
        scene.Camera.Target = new Vector3(3.4f, 1f, -7.6f);
        scene.Load(gpu.Context);

        //Act
        gpu.Draw(scene);
        SunShadowSettings shadows = scene.Lighting.SunShadows;
        (Vector3 low, Vector3 high) = (shadows.RegionMin, shadows.RegionMax);
        scene.SunShadows.IsEnabled = false;
        gpu.Draw(scene);

        //Assert
        shadows.Enabled.Should().BeTrue();
        low.Should().Be(new Vector3(-7f, -0.5f, -18f));
        high.Should().Be(new Vector3(13f, 8f, 2f));
        scene.Lighting.SunShadows.Enabled.Should().BeFalse();
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void the_following_camera_hides_what_is_in_its_way_and_lets_it_come_back()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        SceneObject wall = new(TestGraphics.Box(Vector3.UnitY, "wall")) { Position = new Vector3(0f, 0f, -4f), Height = 3f, Clearance = CameraClearance.Fade };
        scene.Objects.AddRange([new SceneObject(TestGraphics.Box(Vector3.UnitX, "hero")), wall]);
        scene.FollowCamera = new FollowCamera { Pitch = 0.1f, LookAtHeight = 0.5f };
        scene.Load(gpu.Context);

        //Act
        for (int picture = 0; picture < 60; picture++)
            gpu.Draw(scene);
        Picture free = gpu.Draw(scene);
        scene.FollowCamera = null;
        Picture hidden = gpu.Draw(scene);

        //Assert
        free.Middle.R.Should().BeGreaterThan(100);
        free.Middle.G.Should().BeLessThan(60);
        hidden.Middle.G.Should().BeGreaterThan(100);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void near_things_are_drawn_first_and_the_background_last()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        var queue = new SceneQueue();
        scene.Load(gpu.Context);
        var things = new SceneObject[200];
        for (int index = 0; index < things.Length; index++)
            things[index] = new SceneObject(TestGraphics.Box(Vector3.One)) { Position = new Vector3((index * 37) % 200, 0f, 0f), IsBackground = index == 0 };
        queue.Begin(Vector3.Zero);
        foreach (SceneObject thing in things)
            thing.Collect(queue, scene.Models);

        //Act
        queue.Sort();

        //Assert
        queue.Count.Should().Be(200);
        for (int index = 1; index < 199; index++)
            queue[index].World.M41.Should().BeGreaterThan(queue[index - 1].World.M41);
        queue[199].Should().BeSameAs(things[0].Instance);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_picture_of_many_things_makes_no_garbage_of_its_own()
    {
        //Arrange
        var things = new List<SceneObject>();
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        scene.Load(gpu.Context);
        ModelSource box = TestGraphics.Box(Vector3.One);
        for (int index = 0; index < 300; index++)
            things.Add(new SceneObject(box) { Position = new Vector3(index, 0f, 0f), Clearance = CameraClearance.Fade });
        var dancer = new Character3D(TestGraphics.Dancer("idle", "walk"));
        things.Add(dancer);
        var queue = new SceneQueue();
        var follow = new FollowCamera();
        void Prepare(int picture)
        {
            dancer.Speed = picture % 7;
            follow.Target = new Vector3(picture * 0.1f, 0f, 0f);
            follow.Update(scene.Camera, 0.016f);
            follow.ClearView(scene.Camera, things, 0.016f);
            queue.Begin(scene.Camera.Position);
            for (int index = 0; index < things.Count; index++)
            {
                things[index].Advance(0.016f);
                things[index].Collect(queue, scene.Models);
            }

            queue.Sort();
        }

        for (int picture = 0; picture < 50; picture++)
            Prepare(picture);

        //Act
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int picture = 0; picture < 100; picture++)
            Prepare(picture);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        //Assert
        bytes.Should().BeLessThan(100 * 64);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void overlays_are_drawn_in_order_and_one_does_not_disturb_the_next()
    {
        //Arrange
        var scene = new TestScene();
        using var bitmap = new GfxBitmap(new GfxImageInfo(8, 8, GfxColorType.Rgba8888, GfxAlphaType.Premul));
        using var canvas = new GfxCanvas(bitmap);
        var first = new TestOverlay(canvas => canvas.Translate(100f, 100f));
        var second = new TestOverlay(canvas =>
        {
            using var paint = new GfxPaint { Color = GfxColors.Red };
            canvas.DrawRect(new GfxRect(0f, 0f, 4f, 4f), paint);
        });
        scene.AddOverlay(first);
        scene.AddOverlay(second);
        scene.AddOverlay(second);

        //Act
        scene.DrawOverlays(canvas, new GfxSize(8f, 8f));

        //Assert
        scene.Overlays.Should().Equal(first, second);
        bitmap.GetPixel(2, 2).Should().Be(GfxColors.Red);
        scene.RemoveOverlay(second).Should().BeTrue();
        scene.RemoveOverlay(second).Should().BeFalse();
        scene.Overlays.Should().Equal(first);
    }

    [Fact]
    public void a_number_of_samples_the_device_does_not_know_is_refused()
    {
        //Act
        Action set = () => new TestScene().Samples = 3;

        //Assert
        set.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void a_mood_sets_the_light_and_the_sky_also_for_a_new_device()
    {
        //Arrange
        LightMood day = LightMood.Day;
        var scene = new TestScene { ShowsSky = true, Mood = day };
        using (var first = new TestGraphics())
        {
            scene.Load(first.Context);
            first.Draw(scene);
            scene.Unload(first.Context);
        }

        scene.Lighting.Environment.Should().BeNull();
        using var gpu = new TestGraphics();
        scene.Load(gpu.Context);

        //Act
        Picture byDay = gpu.Draw(scene);
        scene.Mood = LightMood.Night;
        Picture atNight = gpu.Draw(scene, 1f);

        //Assert
        byDay[32, 4].B.Should().BeGreaterThan(atNight[32, 4].B + 40);
        scene.Exposure.Should().Be(LightMood.Night.Exposure);
        scene.Lighting.LightIntensity.Should().Be(LightMood.Night.LightIntensity);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void without_a_mood_the_sky_of_the_game_comes_back()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene { ShowsSky = true, Sky = new ProceduralSkyOptions { ZenithColor = new Color4(1f, 0f, 0f), HorizonColor = new Color4(1f, 0f, 0f) } };
        scene.Lighting.EnvironmentIntensity = 1f;
        scene.Mood = LightMood.Night;
        scene.Load(gpu.Context);
        gpu.Draw(scene);

        //Act
        scene.Mood = null;
        scene.Exposure = 1f;
        scene.Lighting.EnvironmentIntensity = 1f;
        Picture picture = gpu.Draw(scene);

        //Assert
        picture[32, 2].R.Should().BeGreaterThan(picture[32, 2].B + 60);
        scene.Unload(gpu.Context);
    }
}
