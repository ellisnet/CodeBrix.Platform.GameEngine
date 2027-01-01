using CodeBrix.Platform.Simple;
using EffectsDemo.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace EffectsDemo.Views;

public sealed partial class MainPage : Page
{
    private const double WheelNotch = 120d;

    private bool _isStarted;
    private bool _isDragging;
    private uint _pointer;
    private Point _from;
    private int _line;

    public MainPage()
    {
        DataContextChanged += (_, _) =>
        {
            //Give the view model's SimpleDialog helpers a XamlRoot to attach dialogs to
            (DataContext as IXamlRootGetter)?.SetXamlRootGetter(() => XamlRoot);
        };

        this.InitializeComponent();

        Picture.PointerPressed += OnPicturePressed;
        Picture.PointerMoved += OnPictureMoved;
        Picture.PointerReleased += OnPictureReleased;
        Picture.PointerCanceled += OnPictureReleased;
        Picture.PointerCaptureLost += OnPictureReleased;
        Picture.PointerWheelChanged += (_, e) => Demo?.Wheel(e.GetCurrentPoint(Picture).Properties.MouseWheelDelta / WheelNotch);

        //Every press and every key ends the tour, also one that a control or the demo itself uses
        AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => Demo?.Touch()), true);
        AddHandler(KeyDownEvent, new KeyEventHandler((_, _) => Demo?.Touch()), true);

        //The keyboard belongs to the demo again after a click on the panel
        AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => DispatcherQueue.TryEnqueue(() => Focus(FocusState.Programmatic))), true);

        //The marked line stays in view in a lower window too
        LinesViewer.SizeChanged += (_, _) => DispatcherQueue.TryEnqueue(() => ShowLine(_line));

        Loaded += (_, _) =>
        {
            if (!_isStarted && Demo is not null)
            {
                _isStarted = true;
                Demo.LineMarked += ShowLine;
                Demo.StartDemo(this);
            }
        };
    }

    private IRunDemo Demo => DataContext as IRunDemo;

    private void OnPicturePressed(object sender, PointerRoutedEventArgs e)
    {
        if (_isDragging)
            return;
        _isDragging = Picture.CapturePointer(e.Pointer);
        _pointer = e.Pointer.PointerId;
        _from = e.GetCurrentPoint(Picture).Position;
    }

    private void OnPictureMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || e.Pointer.PointerId != _pointer)
            return;
        Point to = e.GetCurrentPoint(Picture).Position;
        Demo?.Drag(to.X - _from.X, to.Y - _from.Y);
        _from = to;
    }

    private void OnPictureReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || e.Pointer.PointerId != _pointer)
            return;
        _isDragging = false;
        Picture.ReleasePointerCapture(e.Pointer);
    }

    private void ShowLine(int index)
    {
        _line = index;
        if (Lines.ContainerFromIndex(index) is not FrameworkElement line)
            return;

        //With some space around it, so that the lines before and after it can be seen too
        const double space = 36d;
        double top = line.TransformToVisual(Lines).TransformPoint(default).Y;
        double low = top + line.ActualHeight + space - LinesViewer.ViewportHeight;
        if (top - space < LinesViewer.VerticalOffset)
            LinesViewer.ChangeView(null, top - space, null, true);
        else if (low > LinesViewer.VerticalOffset)
            LinesViewer.ChangeView(null, low, null, true);
    }
}
