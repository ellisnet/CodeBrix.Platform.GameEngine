using Microsoft.UI.Xaml.Controls;
using Slider.ViewModels;

namespace Slider.Views;

/// <summary>
/// The Best Times dialog: the best times of every board size that has any. It is a thin shell over
/// <see cref="BestTimesViewModel"/>.
/// </summary>
public sealed partial class BestTimesDialog : ContentDialog
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BestTimesDialog"/> class.
    /// </summary>
    /// <param name="viewModel">The best times to show.</param>
    public BestTimesDialog(BestTimesViewModel viewModel)
    {
        DataContext = viewModel;

        this.InitializeComponent();
    }
}
