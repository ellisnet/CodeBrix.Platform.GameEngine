using CodeBrix.Platform.Simple;
using Microsoft.UI.Xaml.Controls;
using Torchlight.Brix.ViewModels;
using System;

namespace Torchlight.Brix.Views;

public sealed partial class MainPage : Page
{
    private IManageGameCanvas _gameCanvasManager;

    public MainPage()
    {
        DataContextChanged += (_, _) =>
        {
            //Give the view model's SimpleDialog helpers a XamlRoot to attach dialogs to
            (DataContext as IXamlRootGetter)?.SetXamlRootGetter(() => XamlRoot);

            if (_gameCanvasManager is not null)
                _gameCanvasManager.ExitRequested -= OnExitRequested;

            _gameCanvasManager = DataContext as IManageGameCanvas;

            if (_gameCanvasManager is not null)
                _gameCanvasManager.ExitRequested += OnExitRequested;
        };

        this.InitializeComponent();

        GameCanvas.FirstStarted += (_, _) => _gameCanvasManager?.CanvasFirstStart(GameCanvas);
    }

    //The game raises this on the engine thread when the player presses Esc.
    private void OnExitRequested(object sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(App.RequestExit);
}
