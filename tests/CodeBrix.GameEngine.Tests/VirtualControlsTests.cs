using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Threading;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Touch;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Rendering.Text;
using CodeBrix.GameEngine.Timers;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// The sticks and buttons on the screen: several fingers, what the action map reads from them, when they are shown, where
/// they are, and what is painted. The fingers are simulated.
/// </summary>
public class VirtualControlsTests : IDisposable
{
    private const double Step = 1.0 / 60;

    // 1000 x 600, a unit of 600, no margin: the stick is at (150, 450) with a radius of 90, the button at (880, 480) with 60.
    private readonly VirtualControls _controls;
    private readonly VirtualStick _stick = new(GamepadStick.Left, ScreenCorner.BottomLeft, new Vector2(0.25f, 0.25f)) { IsFloating = false };
    private readonly VirtualButton _jump = new(GamepadButtons.A, "Jump", ScreenCorner.BottomRight, new Vector2(0.2f, 0.2f), 0.1f);
    private readonly List<IGamepadAdapter> _pads = [];
    private readonly FakeTouchInput _touch = new();
    private readonly InputActionMap _map;

    public VirtualControlsTests()
    {
        _controls = new VirtualControls(() => _touch) { Margin = 0f, Visibility = VirtualControlsVisibility.Always };
        _controls.Add(_stick).Add(_jump).SetSize(1000f, 600f);
        _map = new InputActionMap(StandardActions.CreateProfile(), () => null, () => _pads) { VirtualControls = _controls };
        _map.Update(0);
    }

    public void Dispose()
    {
        _map.Detach();
        _controls.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Controls_sit_in_their_corners_with_sizes_from_the_shorter_side()
    {
        _stick.Center.Should().Be(new Vector2(150f, 450f));
        _stick.ScreenRadius.Should().BeApproximately(90f, 1e-3f);
        _jump.Center.Should().Be(new Vector2(880f, 480f));
        _jump.ScreenRadius.Should().BeApproximately(60f, 1e-3f);
    }

    [Theory]
    [InlineData(ScreenCorner.TopLeft, 70f, 130f)]
    [InlineData(ScreenCorner.TopRight, 930f, 130f)]
    [InlineData(ScreenCorner.BottomLeft, 70f, 470f)]
    [InlineData(ScreenCorner.BottomRight, 930f, 470f)]
    public void The_margin_keeps_controls_away_from_the_edges(ScreenCorner corner, float x, float y)
    {
        //Arrange
        var button = new VirtualButton("X", "", corner, new Vector2(0.1f, 0.2f));

        //Act
        _controls.Margin = 10f / 600f;
        _controls.Add(button);

        //Assert
        Vector2.Distance(button.Center, new Vector2(x, y)).Should().BeLessThan(0.01f);
    }

    [Fact]
    public void The_sizes_have_limits_on_very_small_and_very_large_screens()
    {
        //Arrange
        _controls.SmallestSide = 300f;
        _controls.LargestSide = 900f;

        //Act
        _controls.SetSize(200f, 100f);
        float small = _jump.ScreenRadius;
        _controls.SetSize(4000f, 3000f);
        float large = _jump.ScreenRadius;
        _controls.SetSize(float.NaN, 3000f);

        //Assert
        small.Should().BeApproximately(30f, 1e-3f);
        large.Should().BeApproximately(90f, 1e-3f);
        _jump.ScreenRadius.Should().Be(large);
    }

    [Fact]
    public void A_stick_and_a_button_work_at_once_and_the_game_reads_its_usual_actions()
    {
        //Act
        _touch.Begin(1, new Point(150, 450), 0);
        _touch.Move(1, new Point(150, 405), 0);
        _touch.Begin(2, new Point(890, 470), 0);
        _map.Update(Step);
        var first = (_map.GetMove(), _map.WasPressed(StandardActions.Action1), _map.IsHeld(StandardActions.Action1));
        _map.Update(Step);
        bool pressedAgain = _map.WasPressed(StandardActions.Action1);
        _touch.End(2, new Point(890, 470), 0);
        _map.Update(Step);

        //Assert
        first.Should().Be((new Vector2(0f, 0.5f), true, true));
        pressedAgain.Should().BeFalse();
        _map.WasReleased(StandardActions.Action1).Should().BeTrue();
        _map.GetMove().Y.Should().BeApproximately(0.5f, 1e-5f);
        _map.LastDevice.Should().Be(InputDeviceKind.Touch);
    }

    [Fact]
    public void A_stick_works_menus_too_and_ends_at_its_edge()
    {
        //Act
        _touch.Begin(1, new Point(150, 450), 0);
        _touch.Move(1, new Point(900, 450), 0);
        _map.Update(Step);

        //Assert
        _stick.Value.X.Should().Be(1f);
        _map.WasPressed(StandardActions.MenuRight).Should().BeTrue();
        _map.GetActionLabel(StandardActions.MenuRight).Should().Be("Left stick right");
    }

    [Fact]
    public void A_tap_between_two_reads_is_not_lost()
    {
        //Act
        _touch.Begin(1, new Point(880, 480), 0);
        _touch.End(1, new Point(880, 480), 0);
        _map.Update(Step);
        var first = (_map.WasPressed(StandardActions.Action1), _map.IsHeld(StandardActions.Action1));
        _map.Update(Step);

        //Assert
        first.Should().Be((true, true));
        _map.IsHeld(StandardActions.Action1).Should().BeFalse();
    }

    [Fact]
    public void A_finger_that_slides_off_keeps_a_button_or_lets_it_go_as_the_game_wants()
    {
        //Act
        _controls.TouchDown(1, new Vector2(880f, 480f));
        _controls.TouchMove(1, new Vector2(500f, 100f));
        bool keeps = _jump.IsPressed;
        _controls.TouchUp(1);

        _jump.ReleasesWhenLeft = true;
        _controls.TouchDown(1, new Vector2(880f, 480f));
        _controls.TouchMove(1, new Vector2(880f, 410f));
        bool atTheEdge = _jump.IsPressed;
        _controls.TouchMove(1, new Vector2(500f, 100f));
        bool left = _jump.IsPressed;
        _controls.TouchMove(1, new Vector2(880f, 480f));
        bool back = _jump.IsPressed;

        //Assert
        (keeps, atTheEdge, left, back).Should().Be((true, true, false, true));
    }

    [Fact]
    public void A_finger_that_comes_from_elsewhere_or_a_second_one_takes_nothing()
    {
        //Act
        bool outside = _controls.TouchDown(1, new Vector2(500f, 300f));
        _controls.TouchMove(1, new Vector2(880f, 480f));
        bool first = _controls.TouchDown(2, new Vector2(880f, 480f));
        bool second = _controls.TouchDown(3, new Vector2(880f, 480f));
        _controls.TouchUp(3);

        //Assert
        (outside, first, second).Should().Be((false, true, false));
        _jump.TouchId.Should().Be(2);
    }

    [Fact]
    public void A_cancelled_finger_and_an_id_that_comes_again_let_go()
    {
        //Act
        _touch.Begin(1, new Point(150, 360), 0);
        _touch.End(1, new Point(150, 360), 0);
        bool cancelled = _stick.TouchId is null && _stick.Value.Magnitude == 0f;
        _controls.TouchDown(4, new Vector2(150f, 360f));
        _controls.TouchDown(4, new Vector2(880f, 480f));

        //Assert
        cancelled.Should().BeTrue();
        _stick.TouchId.Should().BeNull();
        _jump.TouchId.Should().Be(4);
    }

    [Fact]
    public void A_floating_stick_begins_under_the_finger()
    {
        //Arrange
        _stick.IsFloating = true;

        //Act
        _controls.TouchDown(1, new Vector2(200f, 400f));
        float atFirst = _stick.Value.Magnitude;
        _controls.TouchMove(1, new Vector2(245f, 400f));

        //Assert
        atFirst.Should().Be(0f);
        _stick.Value.X.Should().BeApproximately(0.5f, 1e-4f);
        _stick.DrawnCenter.Should().Be(new Vector2(200f, 400f));
        _controls.ReleaseAll();
        _stick.DrawnCenter.Should().Be(_stick.Center);
    }

    [Fact]
    public void In_the_auto_case_the_first_touch_shows_them_and_a_gamepad_hides_them()
    {
        //Arrange
        _controls.Visibility = VirtualControlsVisibility.Auto;
        var pad = new SimulatedGamepad("one");
        _pads.Add(pad);
        _map.Update(Step);
        bool atFirst = _controls.IsVisible;

        //Act
        _touch.Begin(1, new Point(880, 480), 0);
        _map.Update(Step);
        bool shown = _controls.IsVisible;
        bool acted = _map.WasPressed(StandardActions.Action1);
        _touch.Begin(2, new Point(880, 480), 0);
        _map.Update(Step);
        bool pressed = _map.WasPressed(StandardActions.Action1);
        pad.Pressed.Add(GamepadButtons.Y);
        _map.Update(Step);
        _map.Update(Step);

        //Assert
        (atFirst, shown, acted, pressed).Should().Be((false, true, false, true));
        _controls.IsVisible.Should().BeFalse();
        _jump.IsPressed.Should().BeFalse();
        _map.IsHeld(StandardActions.Action1).Should().BeFalse();
    }

    [Fact]
    public void Never_lets_go_and_takes_no_finger()
    {
        //Arrange
        _controls.TouchDown(1, new Vector2(880f, 480f));

        //Act
        _controls.Visibility = VirtualControlsVisibility.Never;
        bool taken = _controls.TouchDown(2, new Vector2(880f, 480f));

        //Assert
        taken.Should().BeFalse();
        _jump.IsPressed.Should().BeFalse();
    }

    [Fact]
    public void A_pause_of_the_engine_and_the_loss_of_the_focus_let_go_of_everything()
    {
        //Arrange
        _map.Attach(Engine.Instance);
        try
        {
            //Act
            _controls.TouchDown(1, new Vector2(880f, 480f));
            Engine.Instance.Pause();
            bool afterPause = _jump.IsPressed;
            Engine.Instance.Resume();
            _controls.TouchDown(2, new Vector2(880f, 480f));
            Engine.Instance.Input.NoteFocusLost();

            //Assert
            afterPause.Should().BeFalse();
            _jump.IsPressed.Should().BeFalse();
        }
        finally
        {
            Engine.Instance.Resume();
            _map.Detach();
        }
    }

    [Fact]
    public void A_tap_during_a_pause_does_not_reach_the_game()
    {
        //Arrange
        Engine.Instance.Pause();

        //Act
        _controls.TouchDown(1, new Vector2(880f, 480f));
        _controls.TouchUp(1);
        Engine.Instance.Resume();
        _map.Update(Step);

        //Assert
        _map.WasPressed(StandardActions.Action1).Should().BeFalse();
    }

    [Fact]
    public void The_label_of_an_action_is_the_one_on_the_button()
    {
        //Arrange
        _map.LastDevice = InputDeviceKind.Touch;

        //Act & Assert
        _map.GetActionLabel(StandardActions.Action1).Should().Be("Jump");
        _map.GetActionLabel(StandardActions.Action2).Should().Be("X"); // on no button: the gamepad's
    }

    [Fact]
    public void A_button_can_have_a_name_of_the_game()
    {
        //Arrange
        _controls.Add(new VirtualButton("Bomb", "Bomb", ScreenCorner.TopLeft, new Vector2(0.1f, 0.1f)));
        _map.Profile.Bind("Bomb", InputBinding.Key('B'), InputBinding.GamepadButton("Bomb"));
        _map.Update(Step);

        //Act
        _controls.TouchDown(1, new Vector2(60f, 60f));
        _map.Update(Step);

        //Assert
        _map.WasPressed("Bomb").Should().BeTrue();
    }

    [Fact]
    public void Fingers_on_an_element_of_another_size_reach_the_picture()
    {
        //Arrange - a 3D view of 500 x 300 units whose picture has twice as many pixels.
        var adapter = new SizedTouchAdapter { SurfaceSize = new SizeF(500f, 300f) };
        TouchEventPoller.Initialize(adapter, new TouchEventConfiguration(0));
        try
        {
            using var controls = new VirtualControls { Margin = 0f, Visibility = VirtualControlsVisibility.Always };
            var button = new VirtualButton("A", "A", ScreenCorner.BottomRight, new Vector2(0.2f, 0.2f));
            controls.Add(button).SetSize(1000f, 600f);
            _map.VirtualControls = controls;
            _map.Update(Step);

            //Act
            adapter.Active = [new TouchPoint(5, new Point(440, 240), TouchPhase.Began)];
            TouchEventPoller.Instance!.PollForEvents(HighResTimer.GetCurrentTick());

            //Assert
            button.IsPressed.Should().BeTrue();
            _map.VirtualControls = null;
            button.IsPressed.Should().BeFalse();
        }
        finally
        {
            TouchEventPoller.Reset();
        }
    }

    [Fact]
    public void Another_source_of_fingers_is_noticed_and_the_old_one_is_left()
    {
        //Arrange
        ITouchInput source = _touch;
        var other = new FakeTouchInput();
        using var controls = new VirtualControls(() => source) { Margin = 0f, Visibility = VirtualControlsVisibility.Always };
        var button = new VirtualButton("A", "A", ScreenCorner.BottomRight, new Vector2(0.2f, 0.2f));
        controls.Add(button).SetSize(1000f, 600f);
        _map.VirtualControls = controls;
        _touch.Begin(1, new Point(880, 480), 0);
        bool before = button.IsPressed;

        //Act
        source = other;
        _map.Update(Step);
        bool between = button.IsPressed;
        _touch.Begin(2, new Point(880, 480), 0);
        bool old = button.IsPressed;
        other.Begin(3, new Point(880, 480), 0);

        //Assert
        (before, between, old, button.IsPressed).Should().Be((true, false, false, true));
    }

    [Fact]
    public void Nothing_reacts_before_the_size_is_known_and_the_usual_set_is_complete()
    {
        //Arrange
        using var controls = VirtualControls.CreateStandard(withRightStick: true);
        controls.Visibility = VirtualControlsVisibility.Always;

        //Act
        bool early = controls.TouchDown(1, Vector2.Zero);
        controls.SetSize(1280f, 720f);

        //Assert
        early.Should().BeFalse();
        controls.Controls.Count.Should().Be(7);
        foreach (VirtualControl control in controls.Controls)
        {
            foreach (VirtualControl other in controls.Controls)
            {
                if (!ReferenceEquals(control, other))
                {
                    Vector2.Distance(control.Center, other.Center).Should()
                        .BeGreaterThanOrEqualTo(control.ScreenRadius + other.ScreenRadius);
                }
            }

            (control.Center.X - control.ScreenRadius).Should().BeGreaterThanOrEqualTo(0f);
            (control.Center.X + control.ScreenRadius).Should().BeLessThanOrEqualTo(1280f);
            (control.Center.Y + control.ScreenRadius).Should().BeLessThanOrEqualTo(720f);
            (control.Center.Y - control.ScreenRadius).Should().BeGreaterThanOrEqualTo(0f);
        }
    }

    [Fact]
    public void They_are_painted_as_an_overlay_and_a_pressed_button_looks_different()
    {
        //Arrange
        _controls.Look = _controls.Look with { Base = GfxColors.Blue, Pressed = GfxColors.Red, Knob = GfxColors.Lime };
        using var bitmap = new GfxBitmap(1000, 600);

        //Act
        GfxColor idle = Paint(bitmap).GetPixel(880, 480);
        GfxColor knob = bitmap.GetPixel(150, 450);
        GfxColor elsewhere = bitmap.GetPixel(500, 300);
        _controls.TouchDown(1, new Vector2(880f, 480f));
        GfxColor pressed = Paint(bitmap).GetPixel(880, 480);
        _controls.Visibility = VirtualControlsVisibility.Never;
        GfxColor hidden = Paint(bitmap).GetPixel(880, 480);

        //Assert
        (idle, knob, pressed).Should().Be((GfxColors.Blue, GfxColors.Lime, GfxColors.Red));
        elsewhere.Should().Be(GfxColors.Black);
        hidden.Should().Be(GfxColors.Black);
    }

    [Fact]
    public void A_label_needs_a_font_of_the_game()
    {
        //Arrange
        const string key = "virtual-controls-test";
        byte[]? font = FontBytes();
        if (font is null)
        {
            Assert.Skip("No font data is available on this machine.");
            return;
        }

        _controls.Look = _controls.Look with { Base = GfxColors.Black, Label = GfxColors.White, FontKey = key };
        using var bitmap = new GfxBitmap(1000, 600);
        int without = CountLit(Paint(bitmap));

        try
        {
            //Act
            FontManager.Instance.LoadFromBytes(key, font);
            int with = CountLit(Paint(bitmap));

            //Assert
            without.Should().Be(0);
            with.Should().BeGreaterThan(50);
        }
        finally
        {
            FontManager.Instance.Remove(key);
        }

        int CountLit(GfxBitmap picture)
        {
            int lit = 0;
            for (int y = 450; y < 510; y++)
            {
                for (int x = 840; x < 920; x++)
                    lit += picture.GetPixel(x, y).Red > 128 ? 1 : 0;
            }

            return lit;
        }
    }

    [Fact]
    public void Over_the_2D_surface_they_are_painted_only_when_something_changed()
    {
        //Arrange
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        var adapter = new SilentAdapter(1000, 600);
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(adapter);
        host.ViewManager.ConfigureSingleFullView();
        var view = host.ViewManager.Views[0];
        using var backbuffer = new BitmapBackbuffer(1000, 600);
        _controls.Look = _controls.Look with { Base = GfxColors.Blue, Pressed = GfxColors.Red };
        var drawing = new VirtualControlsDrawing(host, view, _controls);
        try
        {
            //Act
            drawing.Update(HighResTimer.GetCurrentTick());
            Rectangle bounds = drawing.ScreenBounds;
            backbuffer.Canvas.Clear(GfxColors.Black);
            drawing.Draw(backbuffer, bounds);
            backbuffer.EndFrame();
            using var snapshot = backbuffer.Snapshot();
            using var picture = GfxBitmap.FromImage(snapshot);

            //Assert
            bounds.Top.Should().BeGreaterThan(200);
            bounds.Contains(820, 420).Should().BeTrue();
            picture.GetPixel(880, 480).Should().Be(GfxColors.Blue);
            int before = _controls.GetPictureHash(GfxRect.Create(1000f, 600f));
            _controls.TouchDown(1, new Vector2(880f, 480f));
            _controls.GetPictureHash(GfxRect.Create(1000f, 600f)).Should().NotBe(before);
        }
        finally
        {
            drawing.Dispose();
            adapter.Dispose();
            var releaser = new Thread(() => Engine.Instance.EngineDispatcher.BindToCurrentThread());
            releaser.Start();
            releaser.Join();
        }
    }

    private GfxBitmap Paint(GfxBitmap bitmap)
    {
        using var canvas = new GfxCanvas(bitmap);
        canvas.Clear(GfxColors.Black);
        ((ISceneOverlay)_controls).Draw(canvas, new GfxSize(bitmap.Width, bitmap.Height));
        canvas.Flush();
        return bitmap;
    }

    private static byte[]? FontBytes()
    {
        try
        {
            using var stream = GfxTypeface.Default.OpenStream(out _);
            using var data = stream is { Length: > 0 } ? GfxData.Create(stream) : null;
            return data?.ToArray();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private sealed class SizedTouchAdapter : ITouchAdapter
    {
        public IReadOnlyList<TouchPoint> Active { get; set; } = [];

        public IReadOnlyList<TouchPoint> ActiveTouches => Active;

        public SizeF? SurfaceSize { get; init; }

        public IReadOnlyList<TouchPoint> ConsumeEndedTouches() => [];
    }

    private sealed class SilentAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height), IDisposable
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }

        public void Dispose()
        {
        }
    }
}
