using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.Host.Screens;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Screens;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SilverAssertions;
using Windows.Foundation;
using Xunit;

namespace CodeBrix.GameEngine.Host.Tests;

/// <summary>Covers <see cref="GameScreenView"/>: what it puts on the page for a screen, without a window.</summary>
[Collection(HeadlessPlatform.CollectionName)]
public class GameScreenViewTests
{
    private readonly GameScreens _screens = new(
        () => false, () => { }, () => { }, () => { },
        () => new InputActionMap(GameScreens.CreateBindings(), () => null, () => null));

    private readonly GameScreenView _view;

    /// <summary>Creates the view.</summary>
    public GameScreenViewTests()
    {
        HeadlessPlatform.EnsureInitialized();
        _view = new GameScreenView { Screens = _screens };
    }

    private static IEnumerable<DependencyObject> Inside(DependencyObject element)
    {
        IEnumerable<DependencyObject> children = element switch
        {
            Panel panel => panel.Children,
            Border { Child: { } child } => [child],
            ScrollViewer { Content: DependencyObject content } => [content],
            _ => [],
        };
        return children.SelectMany(child => Inside(child).Prepend(child));
    }

    private string[] Texts() => Inside(_view).OfType<TextBlock>().Select(block => block.Text).ToArray();

    [Fact]
    public void The_title_is_in_the_middle_when_the_style_says_so()
    {
        //Arrange
        TextAlignment[] Alignments() => Inside(_view).OfType<TextBlock>().Take(3).Select(block => block.TextAlignment).ToArray();
        _screens.Open(new GameScreen("Title") { Subtitle = "Below" }.AddText("Text"));
        TextAlignment[] usual = Alignments();

        //Act
        _screens.Style = new GameScreenStyle { CentersTitle = true };

        //Assert
        usual.Should().Equal(TextAlignment.Left, TextAlignment.Left, TextAlignment.Left);
        Alignments().Should().Equal(TextAlignment.Center, TextAlignment.Center, TextAlignment.Left);
    }

    [Fact]
    public void The_screens_can_be_bound_and_exchanged()
    {
        //Arrange
        _screens.Open(new GameScreen("First"));
        var other = new GameScreens(() => false, () => { }, () => { }, () => { }, () => new InputActionMap(GameScreens.CreateBindings(), () => null, () => null));

        //Act
        _view.SetValue(GameScreenView.ScreensProperty, other);
        var afterExchange = _view.Visibility;
        _screens.Open(new GameScreen("Of nobody"));
        var afterOldOnes = _view.Visibility;
        other.Open(new GameScreen("Second"));

        //Assert
        _view.Screens.Should().BeSameAs(other);
        afterExchange.Should().Be(Visibility.Collapsed);
        afterOldOnes.Should().Be(Visibility.Collapsed);
        Texts().Should().Contain("Second");
    }

    [Fact]
    public void The_view_is_there_only_while_a_screen_is_open()
    {
        //Arrange
        var before = _view.Visibility;

        //Act
        _screens.Open(new GameScreen("Title").AddButton("Start"));
        var open = _view.Visibility;
        _screens.Close();

        //Assert
        before.Should().Be(Visibility.Collapsed);
        open.Should().Be(Visibility.Visible);
        _view.Visibility.Should().Be(Visibility.Collapsed);
        _view.Children.Should().BeEmpty();
    }

    [Fact]
    public void All_parts_of_a_screen_are_shown_in_order()
    {
        //Arrange
        var screen = new GameScreen("Title") { Subtitle = "Subtitle", ButtonsHint = "Press A" }
            .AddText("Text")
            .AddSection("Heading", "One", "Two")
            .AddControls(new GameControlsTable().Add("Walk", "Left stick", "W"))
            .AddButton("Start");

        //Act
        _screens.Open(screen);

        //Assert
        Texts().Should().Equal(
            "Title", "Subtitle", "Text", "Heading", "One", "Two",
            "Controls", "Controller", "Keyboard", "Walk", "Left stick", "W", "Press A");
        _view.GetButton(screen.Buttons[0]).Content.Should().Be("Start");
    }

    [Fact]
    public void The_buttons_take_no_focus_and_the_selected_one_has_a_line()
    {
        //Arrange
        var screen = GameScreen.CreatePause("Title", () => { });
        _screens.Open(screen);
        var first = _view.GetButton(screen.Buttons[0]);
        var second = _view.GetButton(screen.Buttons[1]);

        //Act
        _screens.Select(screen.Buttons[1]);

        //Assert
        first.IsTabStop.Should().BeFalse();
        first.AllowFocusOnInteraction.Should().BeFalse();
        ((SolidColorBrush)first.BorderBrush).Color.A.Should().Be(0);
        ((SolidColorBrush)second.BorderBrush).Color.A.Should().Be(255);
        _view.GetButton(screen.Buttons[0]).Should().BeSameAs(first);
    }

    [Fact]
    public void A_changed_text_is_shown_after_Refresh()
    {
        //Arrange
        var screen = new GameScreen("Old");
        _screens.Open(screen);

        //Act
        screen.Title = "New";
        _screens.Refresh();

        //Assert
        Texts().Should().Equal("New");
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(500, 300)]
    [InlineData(320, 400)]
    public void The_buttons_stay_in_the_window_and_a_long_text_scrolls(double width, double height)
    {
        //Arrange
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The Unicode library of the text layout comes with an application head on this system.");
        HeadlessPlatform.EnsureTextLayout();
        var screen = GameScreen.CreatePause("Title", () => { });
        for (int i = 0; i < 40; i++)
            screen.AddText("A text that is long enough to fill more than one line in a narrow window.");
        _screens.Open(screen);

        //Act
        for (int pass = 0; pass < 2; pass++)
        {
            _view.InvalidateMeasure();
            _view.Measure(new Size(width, height));
            _view.Arrange(new Rect(0, 0, width, height));
        }

        //Assert
        var row = _view.ButtonRow!;
        var place = row.TransformToVisual(_view).TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight));
        row.ActualHeight.Should().BeGreaterThan(0);
        place.Left.Should().BeGreaterThanOrEqualTo(0);
        place.Right.Should().BeLessThanOrEqualTo(width);
        place.Bottom.Should().BeLessThanOrEqualTo(height);
        var scroller = Inside(_view).OfType<ScrollViewer>().Single();
        scroller.ActualHeight.Should().BeLessThan(height);
        scroller.ActualHeight.Should().BeGreaterThan(0);
    }
}
