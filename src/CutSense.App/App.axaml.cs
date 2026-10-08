// WHAT: Application object: loads the theme and opens the main window.
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace CutSense.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // --system <folder> overrides the saved system folder; a plain argument is a file to open.
            var args = desktop.Args ?? Array.Empty<string>();
            var system = args.SkipWhile(a => a != "--system").Skip(1).FirstOrDefault();
            var file = args.FirstOrDefault(a => !a.StartsWith("--") && a != system);
            var state = Startup.Create(system);
            ThemeService.Apply(this, state.Options);
            var window = new MainWindow(state);
            if (file is not null) window.Opened += async (_, _) => await window.OpenFileAtStart(file);
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
