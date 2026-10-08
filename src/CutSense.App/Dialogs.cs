// WHAT: Small modal dialogs and file pickers used by the main window: text input, message, choice
// buttons, and open/save file dialogs.
// HOW: Plain Avalonia windows built in code; each helper returns a Task that completes when the
// dialog closes. File pickers use the owner's StorageProvider and return local paths.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace CutSense.App;

public static class Dialogs
{
    /// <summary>A dialog button; the primary one is accented and runs on Enter.</summary>
    public static Button Btn(string text, Action click, bool primary = false)
    {
        var b = new Button { Content = text, MinWidth = 80 };
        if (primary) b.Classes.Add("primary");
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>
    /// Fills `window` with the common dialog frame (ui-theme.md, Dialogs): optional one-line description,
    /// `content` padded 16 px, and a button row at the bottom right with `primary` rightmost.
    /// Enter runs `primary` (not inside multi-line fields); Esc closes the window as a cancel.
    /// </summary>
    public static void Frame(Window window, string? description, Control content, Button? primary, params Button[] others)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var b in others) row.Children.Add(b);
        if (primary is not null) row.Children.Add(primary);
        var stack = new StackPanel { Margin = new Thickness(16), Spacing = 12 };
        if (description is not null)
            stack.Children.Add(new TextBlock { Text = description, TextWrapping = Avalonia.Media.TextWrapping.Wrap }.Use(TextBlock.ForegroundProperty, "TextMuted"));
        stack.Children.Add(content);
        stack.Children.Add(row);
        window.Content = stack;
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { window.Close(); e.Handled = true; }
            else if (e.Key == Key.Enter && primary is { IsEnabled: true } && !(e.Source is TextBox { AcceptsReturn: true }))
            {
                primary.Focus(); // commits a field that applies on focus loss
                primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                e.Handled = true;
            }
        };
    }

    /// <summary>Shows `body` with one button per label, the first one primary and rightmost; returns the index of the pressed button (-1 when closed).</summary>
    public static async Task<int> Choose(Window owner, string title, string body, params string[] buttons)
    {
        var result = -1;
        var window = new Window
        {
            Title = title, SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false, MaxWidth = 640,
        };
        Button Make(int i) => Btn(buttons[i], () => { result = i; window.Close(); }, primary: i == 0);
        Frame(window, null, new TextBlock { Text = body, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, Make(0),
            Enumerable.Range(1, buttons.Length - 1).Reverse().Select(Make).ToArray());
        await window.ShowDialog(owner);
        return result;
    }

    public static Task<int> Info(Window owner, string title, string body) => Choose(owner, title, body, "OK");

    /// <summary>Asks for one line (or several when `multiline`); null when cancelled.</summary>
    public static async Task<string?> Ask(Window owner, string title, string prompt, string initial = "", bool multiline = false)
    {
        string? result = null;
        var window = new Window
        {
            Title = title, Width = 420, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var box = new TextBox { Text = initial, AcceptsReturn = multiline, Height = multiline ? 120 : double.NaN, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        Frame(window, prompt, box, Btn("OK", () => { result = box.Text ?? ""; window.Close(); }, primary: true), Btn("Cancel", window.Close));
        window.Opened += (_, _) => { box.Focus(); box.SelectAll(); };
        await window.ShowDialog(owner);
        return result;
    }

    public static async Task<string?> OpenFile(Window owner, string title, params (string Name, string Pattern)[] filters)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title, AllowMultiple = false, FileTypeFilter = Filters(filters),
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public static async Task<List<string>> OpenFiles(Window owner, string title, params (string Name, string Pattern)[] filters)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title, AllowMultiple = true, FileTypeFilter = Filters(filters),
        });
        return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
    }

    public static async Task<string?> SaveFile(Window owner, string title, string suggestedName, string? folder, params (string Name, string Pattern)[] filters)
    {
        var options = new FilePickerSaveOptions { Title = title, SuggestedFileName = suggestedName, FileTypeChoices = Filters(filters), ShowOverwritePrompt = true };
        if (folder is not null && Directory.Exists(folder)) options.SuggestedStartLocation = await owner.StorageProvider.TryGetFolderFromPathAsync(folder);
        var file = await owner.StorageProvider.SaveFilePickerAsync(options);
        return file?.TryGetLocalPath();
    }

    private static List<FilePickerFileType> Filters((string Name, string Pattern)[] filters) =>
        filters.Select(f => new FilePickerFileType(f.Name) { Patterns = new[] { f.Pattern } }).ToList();
}
