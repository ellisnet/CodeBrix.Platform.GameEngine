using CodeBrix.Platform.GameEngine.Host.Rendering;
using CodeBrix.Platform.Simple;
using GpuRender.Game;
using System;
using System.Diagnostics;
using System.IO;

namespace GpuRender.ViewModels;

public interface IManageGameCanvas { void CanvasFirstStart(GameSurfaceCanvas canvas); }

[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IManageGameCanvas
{
    private GpuRenderGame _game;

    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");
    }

    #region | Bindable properties |

    //public string Greeting => "Hello from GpuRender!";

    #endregion

    #region | Commands and their implementations |

    //No commands yet...

    #endregion

    #region | IManageGameCanvas implementation |

    public void CanvasFirstStart(GameSurfaceCanvas canvas)
    {
        // This sample is the GpuRendering (GPU) showcase, so GPU rendering is the default; set
        // GPURENDER_USE_CPU=1 to run the identical shader scene on the CpuRendering CPU path for
        // comparison. Either way the render resolution is established from the first layout and a
        // later resize just fits that image into the window (no SetRenderResolution): the shader
        // scene is resolution-independent, unlike SoftRender's fixed 320x200 buffer.
        canvas.UseGpuRendering = Environment.GetEnvironmentVariable("GPURENDER_USE_CPU") != "1";
        Debug.WriteLine($"GpuRender render tier: {(canvas.UseGpuRendering ? "B (GPU)" : "A (CPU)")}");

        _game = new GpuRenderGame(
            canvas,
            Path.Combine(AppContext.BaseDirectory, "CodeBrix.Platform.Fonts.OpenSans", "Fonts", "OpenSans.ttf"));
        _game.Start();
    }

    #endregion
}
