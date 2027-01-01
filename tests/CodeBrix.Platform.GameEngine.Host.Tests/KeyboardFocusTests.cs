using System;
using System.Reflection;
using CodeBrix.Platform.GameEngine.Host.Input.Keyboard;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Host.Tests;

/// <summary>
/// For the tests of the focus: they lend the process an application and a visual tree, which no other test
/// may see.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class FocusCollection
{
    /// <summary>The name of the collection.</summary>
    public const string Name = "Focus";
}

/// <summary>
/// When the keyboard adapter takes the focus: as soon as its element is loaded, also when that was before
/// the adapter was made, but never from a control that is in use.
/// </summary>
[Collection(FocusCollection.Name)]
public class KeyboardFocusTests : IDisposable
{
    private readonly Canvas _surface = Create(() => new Canvas { Width = 50, Height = 50 });
    private readonly Grid _page = new();
    private readonly XamlRoot _root;
    private const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    /// <summary>Puts a page with the surface into a live visual tree, which needs no window.</summary>
    public KeyboardFocusTests()
    {
        _page.Children.Add(_surface);
        typeof(Application).GetField("_startInvoked", Any)!.SetValue(null, true);
        _ = new Application();

        var island = (UIElement)Activator.CreateInstance(
            typeof(UIElement).Assembly.GetType("CodeBrix.Platform.UI.Xaml.Islands.XamlIslandRoot", throwOnError: true)!)!;
        island.GetType().GetProperty("Content")!.SetValue(island, _page);
        _root = island.XamlRoot!;
        _surface.XamlRoot = _root;
    }

    /// <summary>Takes the application away again.</summary>
    public void Dispose()
    {
        typeof(Application).GetProperty(nameof(Application.Current), Any)!.SetValue(null, null);
        typeof(Application).GetField("_startInvoked", Any)!.SetValue(null, false);
        GC.SuppressFinalize(this);
    }

    private static T Create<T>(Func<T> create)
    {
        HeadlessPlatform.EnsureInitialized();
        return create();
    }

    private T Add<T>(T control) where T : FrameworkElement
    {
        _page.Children.Insert(0, control);
        control.XamlRoot = _root;
        RaiseLoaded(control);

        return control;
    }

    // The framework raises it on the next pass of its loop, which does not run in this test.
    private static void RaiseLoaded(UIElement element) =>
        typeof(UIElement).GetMethod("RaiseLoaded", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(element, null);

    private static void RaiseUnloaded(UIElement element) =>
        typeof(UIElement).GetMethod("OnElementUnloaded", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(element, null);

    private object? Focused => FocusManager.GetFocusedElement(_root);

    [Fact]
    public void An_adapter_for_a_loaded_element_takes_the_focus()
    {
        //Arrange
        RaiseLoaded(_surface);

        //Act
        using var adapter = new CodeBrixKeyboardAdapter(_surface);

        //Assert
        Focused.Should().BeSameAs(_surface);
    }

    [Fact]
    public void An_adapter_for_an_element_that_is_loaded_later_takes_the_focus_then_and_every_time()
    {
        //Arrange
        var button = Add(new Button());
        button.Focus(FocusState.Programmatic);
        using var adapter = new CodeBrixKeyboardAdapter(_surface);
        var before = Focused;

        //Act
        RaiseLoaded(_surface);
        var loaded = Focused;
        button.Focus(FocusState.Programmatic);
        RaiseUnloaded(_surface);
        var unloaded = Focused;
        RaiseLoaded(_surface);

        //Assert
        before.Should().BeSameAs(button);
        loaded.Should().BeSameAs(_surface);
        unloaded.Should().BeSameAs(button);
        Focused.Should().BeSameAs(_surface);
    }

    [Fact]
    public void A_button_gives_the_focus_to_the_adapter()
    {
        //Arrange - the first control of the page, or the button that starts the game.
        RaiseLoaded(_surface);
        var button = Add(new Button());
        button.Focus(FocusState.Programmatic);
        var before = Focused;

        //Act
        using var adapter = new CodeBrixKeyboardAdapter(_surface);

        //Assert
        before.Should().BeSameAs(button);
        Focused.Should().BeSameAs(_surface);
    }

    [Fact]
    public void A_text_box_keeps_the_focus()
    {
        //Arrange
        RaiseLoaded(_surface);
        var text = Add(new TextBox());
        text.Focus(FocusState.Programmatic);

        //Act
        using var adapter = new CodeBrixKeyboardAdapter(_surface);

        //Assert
        Focused.Should().BeSameAs(text);
    }

    [Fact]
    public void A_button_in_an_open_popup_keeps_the_focus()
    {
        //Arrange
        RaiseLoaded(_surface);
        var button = new Button();
        var popup = new Popup { XamlRoot = _root, Child = new Grid { Children = { button } } };
        popup.IsOpen = true;
        button.XamlRoot = _root;
        RaiseLoaded(button);
        button.Focus(FocusState.Programmatic);
        var before = Focused;

        //Act
        using var adapter = new CodeBrixKeyboardAdapter(_surface);
        var after = Focused;
        popup.IsOpen = false;

        //Assert
        before.Should().BeSameAs(button);
        after.Should().BeSameAs(button);
    }
}
