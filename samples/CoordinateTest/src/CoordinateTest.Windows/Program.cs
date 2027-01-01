using CodeBrix.Platform.UI.Hosting;
using System;

namespace CoordinateTest;

internal class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        App.InitializeLogging();

        var host = CodeBrixPlatformHostBuilder.Create()
            .App(() => new App())
            .UseWindows()
            .Build();

        host.Run();
    }
}
