using CodeBrix.Platform.GameEngine.Host.Rendering;
using CodeBrix.Platform.Simple;
using System;
using System.Diagnostics;
using System.IO;

namespace Torchlight.Brix.ViewModels;

/// <summary>
/// Implemented by the view model that owns the game host, so the page can hand over its
/// <see cref="GameSurfaceCanvas"/> as soon as the canvas has a real size, and learn that the player wants to
/// leave.
/// </summary>
public interface IManageGameCanvas
{
    /// <summary>Raised when the player wants to leave the game. It is raised on the engine thread.</summary>
    event EventHandler ExitRequested;

    /// <summary>Called once, when the canvas first has a non-zero size.</summary>
    /// <param name="canvas">The canvas the game renders into.</param>
    void CanvasFirstStart(GameSurfaceCanvas canvas);
}

/// <summary>
/// View model for the Torchlight.Brix main page. It owns the <see cref="TorchlightGameHost"/> and chooses the
/// render tier and the render resolution before the canvas builds its scene pipeline.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IManageGameCanvas
{
    private TorchlightGameHost _host;

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");
    }

    #region | Bindable properties |

    //The game draws its own HUD, so the page has no bindable state.

    #endregion

    #region | Commands and their implementations |

    //No commands - every control is a key on the keyboard.

    #endregion

    #region | IManageGameCanvas implementation |

    /// <inheritdoc />
    public event EventHandler ExitRequested;

    /// <inheritdoc />
    public void CanvasFirstStart(GameSurfaceCanvas canvas)
    {
        // Set TORCHLIGHT_USE_CPU=1 to run the identical game on the CPU path, for a side-by-side
        // comparison. UseGpuRendering MUST be set before the first access to canvas.Host - the render
        // tier cannot change once the scene pipeline exists.
        canvas.UseGpuRendering = Environment.GetEnvironmentVariable("TORCHLIGHT_USE_CPU") != "1";
        Debug.WriteLine($"Torchlight render tier: {(canvas.UseGpuRendering ? "GPU" : "CPU")}");

        // The game is drawn in exactly this size. The finished picture is fitted into the window, whatever
        // size that has.
        canvas.SetRenderResolution(TorchlightGameHost.PictureSize.Width, TorchlightGameHost.PictureSize.Height);

        _host = new TorchlightGameHost(
            canvas,
            Path.Combine(AppContext.BaseDirectory, "CodeBrix.Platform.Fonts.OpenSans", "Fonts", "OpenSans.ttf"));
        _host.ExitRequested += (_, e) => ExitRequested?.Invoke(this, e);
        _host.Initialize();
    }

    #endregion
}
