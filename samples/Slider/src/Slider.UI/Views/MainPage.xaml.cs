using CodeBrix.Platform.Simple;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slider.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Storage.Pickers;

namespace Slider.Views;

/// <summary>
/// The page with the puzzle and the panel beside it. It also shows the file pickers and the Best Times
/// dialog for its view model.
/// </summary>
public sealed partial class MainPage : Page, IPuzzleDialogs
{
    private const string SavedPuzzleExtension = ".slider";

    private static readonly string[] _pictureExtensions = [".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp"];

    private IManageGameCanvas _gameCanvasManager;
    private bool _isDialogOpen;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainPage"/> class.
    /// </summary>
    public MainPage()
    {
        DataContextChanged += (_, _) =>
        {
            //Give the view model's SimpleDialog helpers a XamlRoot to attach dialogs to
            (DataContext as IXamlRootGetter)?.SetXamlRootGetter(() => XamlRoot);
            _gameCanvasManager = DataContext as IManageGameCanvas;
            (DataContext as MainViewModel)?.SetDialogs(this);
        };

        this.InitializeComponent();

        GameCanvas.FirstStarted += (_, _) =>
        {
            _gameCanvasManager?.CanvasFirstStart(GameCanvas);
            FocusGame();
        };

        //The arrow keys and Shift reach the game only while its surface has the keyboard. A click on a
        //button or a check box takes the keyboard away, so it goes back when the click is over. The controls
        //mark PointerReleased as handled, hence handledEventsToo.
        Toolbar.AddHandler(
            UIElement.PointerReleasedEvent,
            new PointerEventHandler(OnToolbarPointerReleased),
            handledEventsToo: true);

        ColumnsBox.DropDownClosed += (_, _) => FocusGame();
        RowsBox.DropDownClosed += (_, _) => FocusGame();
    }

    private void OnToolbarPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        //A list or a dialog that has just opened keeps the keyboard until the player is finished with it.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!ColumnsBox.IsDropDownOpen && !RowsBox.IsDropDownOpen && !_isDialogOpen)
                GameCanvas.Focus(FocusState.Programmatic);
        });
    }

    /// <inheritdoc />
    public void FocusGame() =>
        //Later, so that the control that has the keyboard now is finished with the click or the key.
        DispatcherQueue.TryEnqueue(() => GameCanvas.Focus(FocusState.Programmatic));

    /// <inheritdoc />
    public Task<string> PickPictureAsync() =>
        PickFileAsync(PickerLocationId.PicturesLibrary, _pictureExtensions);

    /// <inheritdoc />
    public Task<string> PickSavedPuzzleAsync() =>
        PickFileAsync(PickerLocationId.DocumentsLibrary, SavedPuzzleExtension);

    /// <inheritdoc />
    public async Task<string> PickSaveFileAsync(string suggestedName)
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = suggestedName,
            DefaultFileExtension = SavedPuzzleExtension
        };
        picker.FileTypeChoices.Add("Slider puzzle", new List<string> { SavedPuzzleExtension });

        var file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    /// <inheritdoc />
    public async Task ShowBestTimesAsync(BestTimesViewModel viewModel)
    {
        var dialog = new BestTimesDialog(viewModel) { XamlRoot = XamlRoot };
        _isDialogOpen = true;

        try
        {
            await dialog.ShowAsync();
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private static async Task<string> PickFileAsync(PickerLocationId start, params string[] extensions)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = start };

        foreach (string extension in extensions)
            picker.FileTypeFilter.Add(extension);

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }
}
