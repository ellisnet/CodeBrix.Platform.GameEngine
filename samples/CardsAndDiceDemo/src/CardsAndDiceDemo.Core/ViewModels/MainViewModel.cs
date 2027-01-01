using CodeBrix.Platform.GameEngine.Host.Rendering;
using CodeBrix.Platform.Simple;
using CardsAndDiceDemo.Game;
using System;
using System.Diagnostics;
using System.IO;

namespace CardsAndDiceDemo.ViewModels;

public interface IManageGameCanvas { void CanvasFirstStart(GameSurfaceCanvas canvas); }

[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IManageGameCanvas
{
    private FortuneTableGame _game;

    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");
    }

    #region | Bindable properties |

    //public string Greeting => "Hello from CardsAndDiceDemo!";

    #endregion

    #region | Commands and their implementations |

    //No commands yet...

    #endregion

    #region | IManageGameCanvas implementation |

    public void CanvasFirstStart(GameSurfaceCanvas canvas)
    {
        _game = new FortuneTableGame(
            canvas,
            Path.Combine(AppContext.BaseDirectory, "CodeBrix.Platform.Fonts.OpenSans", "Fonts", "OpenSans.ttf"));
        _game.InitializeGame();
    }

    #endregion
}
