// WHAT: The Tools menu and the System tab of the main window (config-system.md, utilities-tools.md,
// cam-styles-libraries.md): Save settings, Options dialog, system folder, reload of post processors,
// the library tree with its context menu, and the units switch question.
// HOW: The System tab tree is rebuilt from Workspace.Libraries when libraries are added, removed or
// reloaded; plain edits only refresh the node labels so typing in the grid is never interrupted.
// Library edits are not undoable and are written by Save settings (or at exit when enabled).
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using CamAll.Core.Model;
using CamAll.Core.Post;
using CamAll.Core.Session;

namespace CamAll.App;

public partial class MainWindow
{
    private TreeView _systemTree = new();
    private readonly HashSet<object> _systemOpen = new() { "CAM Styles", "Tool Libraries" };

    private void DefineToolsCommands()
    {
        Def("tools.save", "Save Settings", null, SaveSettings);
        Def("tools.saveOnExit", "Save Settings On Exit", null, () => _options.SaveSettingsOnExit = !_options.SaveSettingsOnExit, null, () => _options.SaveSettingsOnExit);
        Def("tools.browse", "Browse System Folder", null, () => OpenExternal(_ws.System?.Root ?? "", null));
        Def("tools.options", "Options...", null, () => _ = ShowOptions());
        Def("tools.reloadPosts", "Reload Post Processors", null, () => { _ws.ReloadPosts(); RebuildSystemTree(); _ws.Log(Severity.Info, "Post processors reloaded.", null, 2); });
    }

    private void SaveSettings()
    {
        try
        {
            var libraries = _ws.LibrariesModified;
            Startup.Save(_state);
            _ws.Log(Severity.Info, libraries ? "Settings and libraries saved." : "Settings saved.", null, 1);
        }
        catch (IOException e)
        {
            _ws.Log(Severity.Error, $"Cannot save settings: {e.Message}");
        }
    }

    private async Task ShowOptions()
    {
        var grid = new PropertyGrid();
        grid.Show(() => _options.Rows(ApplyOptions), "Configuration", "", "node.config");
        var close = new Button { Content = "Close", MinWidth = 80, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8) };
        var window = new Window
        {
            Title = "Options", Width = 560, Height = 680, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new DockPanel { Children = { close, grid } },
        };
        DockPanel.SetDock(close, Dock.Bottom);
        close.Click += (_, _) => window.Close();
        await window.ShowDialog(this);
    }

    /// <summary>Starts `command` with `target` as argument, or the system's default handler of `target`.</summary>
    private void OpenExternal(string target, string? command)
    {
        try
        {
            var info = !string.IsNullOrWhiteSpace(command) ? new ProcessStartInfo(command.Trim()) { ArgumentList = { target } }
                : OperatingSystem.IsWindows() ? new ProcessStartInfo(target) { UseShellExecute = true }
                : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open") { ArgumentList = { target } };
            Process.Start(info);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _ws.Log(Severity.Error, $"Cannot open {target}: {e.Message}");
        }
    }

    /// <summary>Changes the drawing units and asks whether they also become the default for new drawings.</summary>
    private async Task SwitchUnits(Units want)
    {
        _ws.Set("Units", () => _ws.Drawing.Units, v => _ws.Drawing.Units = v, want);
        var name = want == Units.Inch ? "inches" : "millimetres";
        var answer = await Dialogs.Choose(this, "Drawing units", $"Make {name} the default for new drawings?", "Yes", "No");
        if (answer == 0) _options.DrawingUnits = want;
    }

    // ------------------------------------------------------------------ system tab

    private Control BuildSystemTree()
    {
        _systemTree = new TreeView { ContextMenu = new ContextMenu() };
        _systemTree.ContextMenu.Opening += (_, _) => FillSystemMenu(_systemTree.ContextMenu);
        _systemTree.SelectionChanged += (_, _) =>
        {
            var tag = (_systemTree.SelectedItem as TreeViewItem)?.Tag;
            if (tag is "Configuration") _systemGrid.Show(() => _options.Rows(ApplyOptions), "Configuration", "", "node.config");
            else if (tag is StyleLibrary or Style or ToolLibrary or Tool) _systemGrid.Show(() => LibraryRows.For(_ws, tag), tag.GetType().Name.Replace("Library", " library"), LabelOf(tag), tag is Tool or ToolLibrary ? "node.tools" : "node.styles");
            else _systemGrid.Show(null);
        };
        _ws.LibrariesChanged += () => Dispatcher.UIThread.Post(() =>
        {
            RefreshSystemLabels(_systemTree);
            _systemGrid.Refresh();
        });
        RebuildSystemTree();
        return _systemTree;
    }

    private void RebuildSystemTree()
    {
        var selected = (_systemTree.SelectedItem as TreeViewItem)?.Tag;
        foreach (var item in SystemItems(_systemTree).Where(i => i.IsExpanded && i.Tag is not null)) _systemOpen.Add(item.Tag!);
        _systemTree.Items.Clear();
        _systemTree.SelectedItem = null;

        TreeViewItem Node(object tag, IEnumerable<TreeViewItem>? children = null)
        {
            var item = new TreeViewItem { Header = LabelOf(tag), Tag = tag, IsExpanded = _systemOpen.Contains(tag) };
            foreach (var c in children ?? Array.Empty<TreeViewItem>()) item.Items.Add(c);
            item.Expanded += (_, e) => { if (e.Source == item) _systemOpen.Add(tag); };
            item.Collapsed += (_, e) => { if (e.Source == item) _systemOpen.Remove(tag); };
            return item;
        }

        _systemTree.Items.Add(Node("Configuration"));
        _systemTree.Items.Add(Node("CAM Styles", _ws.Libraries.Styles.Select(l => Node(l, l.Styles.Select(s => Node(s))))));
        _systemTree.Items.Add(Node("Tool Libraries", _ws.Libraries.Tools.Select(l => Node(l, l.Tools.Select(t => Node(t))))));
        _systemTree.Items.Add(Node("Post Processors", _ws.Libraries.Posts.Select(p => Node(p))));
        _systemTree.Items.Add(Node("Materials"));
        _systemTree.Items.Add(Node("Machine Definitions"));
        if (selected is not null && SystemItems(_systemTree).FirstOrDefault(i => ReferenceEquals(i.Tag, selected)) is { } again)
            _systemTree.SelectedItem = again;
    }

    private static string LabelOf(object tag) => tag switch
    {
        string s => s,
        StyleLibrary l => l.Name,
        Style s => s.Name == "" ? "(default)" : s.Name,
        ToolLibrary l => l.Name,
        Tool t => $"{t.Index}: {t.Name}",
        PostDefinition p => p.Name,
        _ => tag.ToString() ?? "",
    };

    private static IEnumerable<TreeViewItem> SystemItems(ItemsControl parent)
    {
        foreach (var child in parent.Items.OfType<TreeViewItem>())
        {
            yield return child;
            foreach (var sub in SystemItems(child)) yield return sub;
        }
    }

    private static void RefreshSystemLabels(ItemsControl tree)
    {
        foreach (var item in SystemItems(tree))
            if (item.Tag is { } tag && LabelOf(tag) is var label && !Equals(item.Header, label)) item.Header = label;
    }

    private void FillSystemMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        void Add(string title, Func<Task> run)
        {
            var item = new MenuItem { Header = title };
            item.Click += async (_, _) =>
            {
                try { await run(); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or FormatException)
                {
                    _ws.Log(Severity.Error, e.Message);
                }
            };
            menu.Items.Add(item);
        }

        switch ((_systemTree.SelectedItem as TreeViewItem)?.Tag)
        {
            case "CAM Styles":
                Add("New style library...", async () =>
                {
                    if (await Dialogs.Ask(this, "New style library", "Name (for example Wood-mm):") is { } n && n.Trim() != "") { _ws.AddStyleLibrary(n.Trim()); RebuildSystemTree(); }
                });
                break;
            case "Tool Libraries":
                Add("New tool library...", async () =>
                {
                    if (await Dialogs.Ask(this, "New tool library", "Name (for example Router-mm):") is { } n && n.Trim() != "") { _ws.AddToolLibrary(n.Trim()); RebuildSystemTree(); }
                });
                break;
            case StyleLibrary lib:
                Add("New style...", async () =>
                {
                    if (await Dialogs.Ask(this, "New style", "Style name:") is { } n && n.Trim() != "") { LibraryRows.AddStyle(_ws, lib, n.Trim()); RebuildSystemTree(); }
                });
                break;
            case Style style when LibraryRows.OwnerOf(_ws, style) is { } owner:
                Add("New variant...", async () =>
                {
                    if (await Dialogs.Ask(this, "New style variant", $"Name of the variant of '{LabelOf(style)}':") is { } n && n.Trim() != "") { LibraryRows.AddVariant(_ws, owner, style, n.Trim()); RebuildSystemTree(); }
                });
                if (style.Name != "") Add("Delete", () => { LibraryRows.RemoveStyle(_ws, owner, style); RebuildSystemTree(); return Task.CompletedTask; });
                break;
            case ToolLibrary lib:
                Add("New tool", () => { LibraryRows.AddTool(_ws, lib); RebuildSystemTree(); return Task.CompletedTask; });
                break;
            case Tool tool when LibraryRows.OwnerOf(_ws, tool) is { } owner:
                Add("Delete", () => { LibraryRows.RemoveTool(_ws, owner, tool); RebuildSystemTree(); return Task.CompletedTask; });
                break;
            case PostDefinition post when _ws.System is { } system:
                Add("Edit in text editor", () =>
                {
                    OpenExternal(Path.Combine(system.Post, post.Name + PostFiles.Extension), _options.GcodeEditor);
                    return Task.CompletedTask;
                });
                break;
        }
        if (menu.Items.Count == 0) menu.Items.Add(new MenuItem { Header = "(no actions)", IsEnabled = false });
    }
}
