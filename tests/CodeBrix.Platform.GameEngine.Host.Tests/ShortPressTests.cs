using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CodeBrix.Platform.GameEngine.Host.Hosting;
using CodeBrix.Platform.GameEngine.Host.Input.Keyboard;
using CodeBrix.Platform.GameEngine.Host.Input.Mouse;
using CodeBrix.Platform.GameEngine.Input.Keyboard;
using CodeBrix.Platform.GameEngine.Input.Mouse;
using CodeBrix.Platform.GameEngine.Timers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using SilverAssertions;
using Windows.System;
using Xunit;
using WuxPointerUpdateKind = Windows.UI.Input.PointerUpdateKind;

namespace CodeBrix.Platform.GameEngine.Host.Tests;

/// <summary>
/// For tests that poll the input themselves: the pollers belong to the whole process, so no other test may
/// run the engine at the same time.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class InputPollingCollection
{
    /// <summary>The name of the collection.</summary>
    public const string Name = "Polling the input";
}

/// <summary>
/// Clicks and key presses shorter than the time between two polls, from the events of a real element
/// through the adapters to the events of the engine.
/// </summary>
[Collection(InputPollingCollection.Name)]
public class ShortPressTests : IDisposable
{
    private static readonly long Poll = HighResTimer.TicksPerSecond / 60;

    private readonly Canvas _surface;
    private readonly List<string> _events = new();
    private long _tick = HighResTimer.TicksPerSecond;

    /// <summary>Makes the element.</summary>
    public ShortPressTests()
    {
        HeadlessPlatform.EnsureInitialized();
        _surface = new Canvas();
    }

    /// <summary>Clears the global pollers.</summary>
    public void Dispose()
    {
        MouseEventPoller.Reset();
        KeyboardEventPoller.ResetForTests();
        GC.SuppressFinalize(this);
    }

    private void StartMouse()
    {
        MouseEventPoller.Initialize(new CodeBrixMouseAdapter(_surface), new MouseEventConfiguration(trackMouseMovement: false));
        MouseEventPoller.Instance!.MouseEvent += e =>
        {
            var left = e.ButtonStates[MouseButton.Left];
            _events.Add(left.JustPressed ? "down" : left.JustReleased ? "up" : "held");
        };
        PollMouse();
    }

    private void PollMouse(int times = 1)
    {
        for (int i = 0; i < times; i++)
            MouseEventPoller.Instance!.PollForEvents(_tick += Poll);
    }

    private void Press() => TestPointerEvents.RaiseAsInput(_surface, UIElement.PointerPressedEvent,
        TestPointerEvents.Create(_surface, WuxPointerUpdateKind.LeftButtonPressed, leftPressed: true));

    private void Release() => TestPointerEvents.RaiseAsInput(_surface, UIElement.PointerReleasedEvent,
        TestPointerEvents.Create(_surface, WuxPointerUpdateKind.LeftButtonReleased));

    [Fact]
    public void A_click_between_two_polls_reaches_the_game_as_a_press_and_a_release()
    {
        //Arrange
        StartMouse();

        //Act
        Press();
        Release();
        PollMouse(4);

        //Assert
        _events.Should().Equal("down", "up");
    }

    [Fact]
    public void A_press_whose_capture_is_lost_at_once_does_not_reach_the_game()
    {
        //Arrange
        StartMouse();

        //Act
        Press();
        _surface.ReleasePointerCaptures();
        PollMouse(4);

        //Assert
        _events.Should().BeEmpty();
    }

    [Fact]
    public void A_reported_press_whose_capture_is_lost_ends_as_released()
    {
        //Arrange
        StartMouse();
        Press();
        PollMouse();

        //Act
        _surface.ReleasePointerCaptures();
        PollMouse(3);

        //Assert
        _events.Should().Equal("down", "up");
    }

    [Fact]
    public void PressedButtons_that_were_handed_out_do_not_change_any_more()
    {
        //Arrange
        using var adapter = new CodeBrixMouseAdapter(_surface);
        Press();
        var pressed = adapter.PressedButtons;

        //Act
        Release();

        //Assert
        pressed.Should().Contain(MouseButton.Left);
        adapter.PressedButtons.Should().BeEmpty();
    }

    [Fact]
    public void A_key_pressed_between_two_polls_reaches_the_game_once()
    {
        //Arrange
        using var adapter = new CodeBrixKeyboardAdapter(_surface);
        KeyboardEventPoller.Initialize(adapter);
        var poller = KeyboardEventPoller.Instance!;
        poller.KeyDown += e => _events.Add(e.KeyAction.ToString());
        poller.StartMonitoringKey((int)VirtualKey.Space, "Space", timeBetweenEvents: 1000);
        poller.PollForEvents(_tick += Poll);

        //Act - the second KeyDown is the repeat of a held key.
        RaiseKey(UIElement.KeyDownEvent);
        RaiseKey(UIElement.KeyDownEvent);
        RaiseKey(UIElement.KeyUpEvent);
        FinishReleases(adapter);

        for (int i = 0; i < 4; i++)
            poller.PollForEvents(_tick += Poll);

        //Assert
        _events.Should().Equal("Pressed", "Released");
    }

    [Fact]
    public void A_key_held_while_the_window_loses_the_keyboard_is_released()
    {
        //Arrange - the KeyUp goes to the other window.
        using var adapter = new CodeBrixKeyboardAdapter(_surface);
        KeyboardEventPoller.Initialize(adapter);
        RaiseKey(UIElement.KeyDownEvent);
        bool wasDown = adapter.IsDown((int)VirtualKey.Space);

        //Act
        GameWindowLifecycle.ReleaseHeldKeys(null);
        FinishReleases(adapter);

        //Assert
        wasDown.Should().BeTrue();
        adapter.IsDown((int)VirtualKey.Space).Should().BeFalse();
    }

    [Fact]
    public void A_key_pressed_again_after_the_window_has_lost_the_keyboard_is_down()
    {
        //Arrange
        using var adapter = new CodeBrixKeyboardAdapter(_surface);
        KeyboardEventPoller.Initialize(adapter);
        RaiseKey(UIElement.KeyDownEvent);
        GameWindowLifecycle.ReleaseHeldKeys(null);
        FinishReleases(adapter);

        //Act
        RaiseKey(UIElement.KeyDownEvent);

        //Assert
        adapter.IsDown((int)VirtualKey.Space).Should().BeTrue();
        adapter.GetPressCount((int)VirtualKey.Space).Should().Be(2);
    }

    // A release is shown on a later pass of the dispatcher, which does not run in this test.
    private static void FinishReleases(CodeBrixKeyboardAdapter adapter) =>
        typeof(CodeBrixKeyboardAdapter)
            .GetMethod("FinalizeReleases", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(adapter, null);

    // The constructor of the args and the raise method are internal to the framework.
    private void RaiseKey(RoutedEvent routedEvent)
    {
        var constructor = typeof(KeyRoutedEventArgs)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(candidate => candidate.GetParameters().Length == 5);
        var args = constructor.Invoke([_surface, VirtualKey.Space, VirtualKeyModifiers.None, null, null]);
        var raise = typeof(UIElement)
            .GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(method => method.Name == "RaiseEvent" && method.GetParameters().Length == 3);

        raise.Invoke(_surface, [routedEvent, args, Activator.CreateInstance(raise.GetParameters()[2].ParameterType)]);
    }
}
