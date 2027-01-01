using CodeBrix.Platform.Simple;
using Microsoft.UI.Xaml.Controls;
using Campfire.Brix.ViewModels;

namespace Campfire.Brix.Views;

public sealed partial class MainPage : Page
{
    private bool _isStarted;

    public MainPage()
    {
        DataContextChanged += (_, _) =>
        {
            //Give the view model's SimpleDialog helpers a XamlRoot to attach dialogs to
            (DataContext as IXamlRootGetter)?.SetXamlRootGetter(() => XamlRoot);
        };

        this.InitializeComponent();

        Loaded += (_, _) =>
        {
            if (!_isStarted)
            {
                _isStarted = true;
                (DataContext as IRunGame)?.StartGame(this);
            }
        };
    }
}
