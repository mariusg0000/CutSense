// WHAT: Toolbox editing (ui-workspace.md, Configurable toolbox): the "Customize toolbox" mode with a "+" picker,
// and the right-click menu (Remove, Move up, Move down, Reset toolbox) on every toolbox button.
// HOW: All edits go through ToolboxLayout on Options.Toolbox, then RebuildToolbox; the options file is written by
// the existing save-on-exit path. The picker reuses CommandSearch over the command table.
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using CamAll.Core.Session;

namespace CamAll.App;

public partial class MainWindow
{
    private bool _toolboxEdit;

    private MenuItem CustomizeItem()
    {
        var item = new MenuItem { Header = "Customize toolbox...", Icon = _toolboxEdit ? "✓" : null };
        item.Click += (_, _) => { _toolboxEdit = !_toolboxEdit; RebuildToolbox(); };
        return item;
    }

    private void AttachToolboxMenu(Button button, string id)
    {
        var menu = new ContextMenu();
        menu.Items.Add(EditItem("Remove", () => ToolboxLayout.Remove(_options.Toolbox, id)));
        menu.Items.Add(EditItem("Move up", () => ToolboxLayout.Move(_options.Toolbox, id, -1)));
        menu.Items.Add(EditItem("Move down", () => ToolboxLayout.Move(_options.Toolbox, id, 1)));
        menu.Items.Add(new Separator());
        menu.Items.Add(EditItem("Reset toolbox", () => ToolboxLayout.Reset(_options.Toolbox)));
        button.ContextMenu = menu;
    }

    private MenuItem EditItem(string header, Action edit)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => { edit(); RebuildToolbox(); };
        return item;
    }

    private Button AddToolButton()
    {
        var b = new Button { Content = "+", Focusable = false, MinWidth = 32 };
        b.Classes.Add("subtle");
        ToolTip.SetTip(b, "Add a tool");
        var box = new TextBox { PlaceholderText = "Search commands", Width = 260 };
        var list = new ListBox { MaxHeight = 280, Width = 260 };
        var all = new List<CommandEntry>();
        var shown = new List<CommandEntry>();
        void Update()
        {
            var query = box.Text ?? "";
            shown = query.Trim().Length == 0 ? all : CommandSearch.Find(all, query, Array.Empty<string>()).Take(30).ToList();
            list.ItemsSource = shown.Select(c => $"{c.Title}   ({c.Path})").ToList();
        }
        void Choose()
        {
            if (list.SelectedIndex < 0 || list.SelectedIndex >= shown.Count) return;
            ToolboxLayout.Add(_options.Toolbox, shown[list.SelectedIndex].Id);
            RebuildToolbox();
        }
        box.TextChanged += (_, _) => Update();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Down) list.SelectedIndex = Math.Min(shown.Count - 1, list.SelectedIndex + 1);
            else if (e.Key == Key.Up) list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1);
            else if (e.Key == Key.Enter) { if (list.SelectedIndex < 0) list.SelectedIndex = 0; Choose(); }
            else return;
            e.Handled = true;
        };
        list.DoubleTapped += (_, _) => Choose();
        var flyout = new Flyout { Content = new StackPanel { Spacing = 4, Children = { box, list } } };
        flyout.Opening += (_, _) =>
        {
            all = _cmds.Select(kv => new CommandEntry(kv.Key, kv.Value.Title, PathOf(kv.Key), null, true)).ToList();
            box.Text = "";
            Update();
        };
        flyout.Opened += (_, _) => box.Focus();
        b.Flyout = flyout;
        return b;
    }
}
