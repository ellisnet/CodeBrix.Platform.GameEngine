using Android.App;
using Android.Content.PM;
using CodeBrix.Android.UI.Hosting;

namespace Campfire.Brix;

/// <summary>
/// The launcher activity that shows the app's XAML window, in landscape whichever way the device
/// is held. HandledConfigurationChanges keeps the activity alive when the window is resized,
/// docked, rotated or switched to dark mode.
/// </summary>
[Activity(
    Label = "Campfire.Brix",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@style/Theme.Material3.DayNight.NoActionBar",
    ConfigurationChanges = CodeBrixActivity.HandledConfigurationChanges)]
public class MainActivity : CodeBrixActivity
{
}
