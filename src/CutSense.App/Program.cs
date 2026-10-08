// WHAT: Entry point of the CutSense desktop application.
// HOW: Builds the Avalonia application with the platform defaults and starts the classic desktop lifetime.
using Avalonia;

namespace CutSense.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
