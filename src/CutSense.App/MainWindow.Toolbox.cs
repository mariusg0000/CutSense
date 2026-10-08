// WHAT: Toolbox editing (ui-workspace.md, Configurable toolbox): the always-visible "+" picker,
// and the right-click menu (Remove, Move up, Move down, Reset toolbox) on every toolbox button.
// HOW: All edits go through ToolboxLayout on the current workspace list, then RebuildToolbox; the options file is written by
// the existing save-on-exit path. The picker reuses CommandSearch over the command table.
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private void AttachToolboxMenu(Button button, string id)
    {
        var menu = new ContextMenu();
        menu.Items.Add(EditItem("Remove", () => ToolboxLayout.Remove(ToolboxIds, id)));
        menu.Items.Add(EditItem("Move up", () => ToolboxLayout.Move(ToolboxIds, id, -1)));
        menu.Items.Add(EditItem("Move down", () => ToolboxLayout.Move(ToolboxIds, id, 1)));
        menu.Items.Add(new Separator());
        menu.Items.Add(EditItem("Reset toolbox", () => ToolboxLayout.Reset(ToolboxIds, Workspaces[_workspace].Id)));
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
        var b = new Button { Content = Icons.Of("app.add", 18), Focusable = false };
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
            ToolboxLayout.Add(ToolboxIds, shown[list.SelectedIndex].Id);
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
            var ws = Workspaces[_workspace].Id;
            all = _cmds.Where(kv => kv.Key != "tool.select" && (WorkspaceOf(kv.Key) is not { } w || w == ws)).Select(kv => new CommandEntry(kv.Key, kv.Value.Title, PathOf(kv.Key), null, true)).ToList();
            box.Text = "";
            Update();
        };
        flyout.Opened += (_, _) => box.Focus();
        b.Flyout = flyout;
        return b;
    }
}
