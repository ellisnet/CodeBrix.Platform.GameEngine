using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.Platform.UI.Graphics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CodeBrix.GameEngine.Host.Graphics3D;

/// <summary>
/// Shows a <see cref="GameScene3D"/> on a page: one new picture for each frame of the page, so that every movement is even.
/// Elements put into it are shown over the picture.
/// </summary>
/// <remarks>
/// <code>
/// &lt;game3d:Game3DView Scene="{Binding Scene}" /&gt;
/// </code>
/// The scene is loaded, drawn and unloaded on the thread of the page. Keep the scene and not the view: a scene that is given to
/// another view goes on there.
/// </remarks>
public sealed partial class Game3DView : Grid
{
    private readonly SceneRenderer _renderer = new();

    /// <summary>Creates the view.</summary>
    public Game3DView()
    {
        RenderView = new WebGpuRenderView
        {
            FrameDriver = WebGpuFrameDriver.PagePaced,
            TargetFrameRate = 0d,
            Renderer = _renderer,
        };
        Children.Add(RenderView);
    }

    /// <summary>Identifies the <see cref="Scene"/> dependency property.</summary>
    public static readonly DependencyProperty SceneProperty = DependencyProperty.Register(
        nameof(Scene), typeof(GameScene3D), typeof(Game3DView),
        new PropertyMetadata(null, static (view, change) => ((Game3DView)view)._renderer.Scene = change.NewValue as GameScene3D));

    /// <summary>Gets or sets the scene that is shown; <see langword="null"/> for none.</summary>
    public GameScene3D? Scene
    {
        get => (GameScene3D?)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    /// <summary>Identifies the <see cref="IsPaused"/> dependency property.</summary>
    public static readonly DependencyProperty IsPausedProperty = DependencyProperty.Register(
        nameof(IsPaused), typeof(bool), typeof(Game3DView),
        new PropertyMetadata(false, static (view, change) => ((Game3DView)view).RenderView.IsPaused = (bool)change.NewValue));

    /// <summary>
    /// Gets or sets whether no new pictures are drawn; the last one stays. It saves the work while a page covers the game. To
    /// go on drawing a game in which nothing moves, use <see cref="GameScene3D.IsPaused"/>.
    /// </summary>
    public bool IsPaused
    {
        get => (bool)GetValue(IsPausedProperty);
        set => SetValue(IsPausedProperty, value);
    }

    /// <summary>Identifies the <see cref="TargetFrameRate"/> dependency property.</summary>
    public static readonly DependencyProperty TargetFrameRateProperty = DependencyProperty.Register(
        nameof(TargetFrameRate), typeof(double), typeof(Game3DView),
        new PropertyMetadata(0d, static (view, change) => ((Game3DView)view).RenderView.TargetFrameRate = (double)change.NewValue));

    /// <summary>Gets or sets the most pictures in a second; 0, the default, for one with each frame of the page.</summary>
    public double TargetFrameRate
    {
        get => (double)GetValue(TargetFrameRateProperty);
        set => SetValue(TargetFrameRateProperty, value);
    }

    /// <summary>Gets the view that draws, for its other settings and its events, such as the one for a lost device.</summary>
    public WebGpuRenderView RenderView { get; }
}
