// WHAT: Small modal dialogs and file pickers used by the main window: text input, message, choice
// buttons, and open/save file dialogs.
// HOW: Plain Avalonia windows built in code; each helper returns a Task that completes when the
// dialog closes. File pickers use the owner's StorageProvider and return local paths.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace CamAll.App;

public static class Dialogs
{
    /// <summary>Shows `body` with one button per label; returns the index of the pressed button (-1 when closed).</summary>
    public static async Task<int> Choose(Window owner, string title, string body, params string[] buttons)
    {
        var result = -1;
        var window = new Window
        {
            Title = title, SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false, MaxWidth = 640,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        for (var i = 0; i < buttons.Length; i++)
        {
            var index = i;
            var b = new Button { Content = buttons[i], MinWidth = 70 };
            b.Click += (_, _) => { result = index; window.Close(); };
            row.Children.Add(b);
        }
        window.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 14,
            Children = { new TextBlock { Text = body, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, row },
        };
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
        var ok = new Button { Content = "OK", MinWidth = 70, IsDefault = !multiline };
        var cancel = new Button { Content = "Cancel", MinWidth = 70, IsCancel = true };
        ok.Click += (_, _) => { result = box.Text ?? ""; window.Close(); };
        cancel.Click += (_, _) => window.Close();
        window.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 10,
            Children =
            {
                new TextBlock { Text = prompt, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                box,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
            },
        };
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
