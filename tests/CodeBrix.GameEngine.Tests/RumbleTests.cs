using System;
using System.Linq;
using System.Threading;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>Rumble through the engine: which gamepad, which values, and when it stops. The gamepads are simulated.</summary>
public class RumbleTests : IDisposable
{
    private readonly double _interval = Engine.Instance.Configuration.TimeBetweenGamepadStateUpdates;

    public RumbleTests() => Engine.Instance.Configuration.TimeBetweenGamepadStateUpdates = 0;

    public void Dispose()
    {
        if (Engine.Instance.IsPaused)
            Engine.Instance.Resume();
        if (Engine.Instance.IsRunning)
            Engine.Instance.StopAndWait();
        Engine.Instance.Configuration.TimeBetweenGamepadStateUpdates = _interval;
        Engine.Instance.Input.GamepadManager = null;
        GC.SuppressFinalize(this);
    }

    private static EngineInputSystems Input => Engine.Instance.Input;

    private static void Refresh() => Input.UpdateGamepadState(HighResTimer.GetCurrentTick());

    [Fact]
    public void Values_are_brought_into_range_and_what_is_no_number_is_zero()
    {
        //Arrange & Act
        var large = new RumbleEffect(2f, -1f, 99);
        var odd = new RumbleEffect(float.NaN, float.PositiveInfinity, double.NaN);

        //Assert
        (large.Low, large.High, large.Seconds).Should().Be((1f, 0f, RumbleEffect.MaximumSeconds));
        large.IsStop.Should().BeFalse();
        (odd.Low, odd.High, odd.Seconds).Should().Be((0f, 1f, 0.0));
        odd.IsStop.Should().BeTrue();
        new RumbleEffect(0f, 0f, 1).IsStop.Should().BeTrue();
        new RumbleEffect(1f, 1f, 0).IsStop.Should().BeTrue();
        new RumbleEffect(1f, 1f, double.PositiveInfinity).IsStop.Should().BeTrue();
    }

    [Fact]
    public void Without_gamepad_support_nothing_has_started()
    {
        Input.GamepadManager = null;

        Input.Rumble(1f, 1f, 1).Should().Be(RumbleResult.NotStarted);
        Input.LastGamepadId.Should().BeNull();
    }

    [Fact]
    public void Without_a_gamepad_or_with_a_wrong_id_there_is_no_such_pad()
    {
        //Arrange
        var manager = new SimulatedGamepadManager();
        Input.GamepadManager = manager;

        //Act
        var none = Input.Rumble(1f, 1f, 1);
        manager.Connect(new SimulatedGamepad("one"));
        var wrong = Input.Rumble("two", 1f, 1f, 1);

        //Assert
        none.Should().Be(RumbleResult.NoSuchPad);
        wrong.Should().Be(RumbleResult.NoSuchPad);
    }

    [Fact]
    public void The_gamepad_used_last_rumbles_and_the_first_one_before_that()
    {
        //Arrange
        var one = new SimulatedGamepad("one");
        var two = new SimulatedGamepad("two");
        Input.GamepadManager = new SimulatedGamepadManager(one, two);
        Refresh();

        //Act
        Input.Rumble(0.1f, 0f, 1);
        one.LeftStick = new GamepadStickState(1f, 0f);
        Refresh();
        two.Press(GamepadButtons.A);
        Refresh();
        Input.Rumble(0.2f, 0f, 1); // the first one still holds its stick, the second one pressed later
        var byId = Input.Rumble("one", 0.3f, 0f, 1);

        //Assert
        one.RumbleRequests.Select(effect => effect.Low).Should().Equal(0.1f, 0.3f);
        two.RumbleRequests.Select(effect => effect.Low).Should().Equal(0.2f);
        byId.Should().Be(RumbleResult.Accepted);
    }

    [Fact]
    public void When_the_gamepad_used_last_is_gone_the_next_one_is_taken()
    {
        //Arrange
        var one = new SimulatedGamepad("one");
        var two = new SimulatedGamepad("two") { RightTrigger = 1f };
        var manager = new SimulatedGamepadManager(one, two);
        Input.GamepadManager = manager;
        Refresh();
        var before = Input.LastGamepadId;

        //Act
        manager.Disconnect(two);
        Refresh();

        //Assert
        before.Should().Be("two");
        Input.LastGamepadId.Should().Be("one");
    }

    [Fact]
    public void A_gamepad_written_before_rumble_existed_still_works()
    {
        //Arrange
        IGamepadAdapter plain = new PlainGamepad("plain");
        IGamepadManager<IGamepadAdapter> manager = new SimulatedGamepadManager(plain);
        Input.GamepadManager = manager;

        //Act
        var result = Input.Rumble(1f, 1f, 1);
        manager.StopRumble();

        //Assert
        result.Should().Be(RumbleResult.NotSupported);
        plain.HasRumble.Should().BeFalse();
        plain.Style.Should().Be(GamepadStyle.Generic);
        GamepadLabels.GetLabel(plain, GamepadButtons.Start).Should().Be("Start");
    }

    [Fact]
    public void A_pause_of_the_engine_stops_it_and_takes_no_new_one()
    {
        //Arrange
        var pad = new SimulatedGamepad("one");
        Input.GamepadManager = new SimulatedGamepadManager(pad);
        Input.Rumble(1f, 1f, 5);

        //Act
        Engine.Instance.Pause();
        bool stopped = pad.RumbleRequests[^1].IsStop;
        var during = Input.Rumble(1f, 1f, 5);
        Engine.Instance.Resume();
        var after = Input.Rumble(1f, 1f, 5);

        //Assert
        stopped.Should().BeTrue();
        during.Should().Be(RumbleResult.NotStarted);
        after.Should().Be(RumbleResult.Accepted);
    }

    [Fact]
    public void The_end_of_the_engine_stops_it()
    {
        //Arrange
        var pad = new SimulatedGamepad("one");
        Input.GamepadManager = new SimulatedGamepadManager(pad);
        Engine.Instance.StartTimerDriven(new SynchronizationContext());
        Input.Rumble(1f, 1f, 5);

        //Act
        Engine.Instance.Stop();

        //Assert
        pad.RumbleRequests[^1].IsStop.Should().BeTrue();
    }
}
