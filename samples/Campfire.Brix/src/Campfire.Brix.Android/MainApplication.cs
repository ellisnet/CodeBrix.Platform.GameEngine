using Android.App;
using Android.Runtime;
using CodeBrix.Android.UI.Hosting;
using System;

namespace Campfire.Brix;

/// <summary>
/// The Android application. CodeBrixApplication sets up logging (logcat) and the Android
/// implementation of CodeBrix.Platform; the first activity then starts the shared App
/// (App.xaml.cs runs unchanged).
/// </summary>
[Application]
public class MainApplication : CodeBrixApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership transfer)
        : base(handle, transfer)
    {
    }

    protected override Microsoft.UI.Xaml.Application CreateApp() => new App();
}
