using System.Globalization;
using System.Windows;
using SimpleCapGIF.Localization;
using SimpleCapGIF.Windows.Encoding;

namespace SimpleCapGIF.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Length > 0 && e.Args[0] == "--runtime-smoke")
        {
            Shutdown(e.Args.Length == 2 ? PackagedRuntimeSmoke.RunAsync(e.Args[1]).GetAwaiter().GetResult() : 2);
            return;
        }
        UiCultureResolver.ApplyFromWindows(CultureInfo.CurrentUICulture);
        base.OnStartup(e);
        new MainWindow().Show();
    }
}
