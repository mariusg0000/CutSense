// WHAT: The Inspector of a MOP (cam-parameters-presets.md): rows grouped in sections (Header, Tool, Depth,
// the operation's sections, Feeds and speeds, More), each row a label, a narrow input with the inherited
// value as placeholder and a unit, and a segmented or dropdown editor for choices.
// HOW: Rows come from PropertyRows.For and carry Section/Unit/Visible/Placeholder/IsOwn/Reset, so this control
// only lays them out. A row marked own shows a dot before its label; clicking the dot resets it to the
// inherited value. Visibility is re-evaluated on Refresh (a value change can show or hide other rows); the
// editors are not rebuilt, so typing is not interrupted. The More section starts collapsed and its state is
// remembered. Save as preset and Update preset sit under the Preset row and call the Workspace.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public sealed class MopInspector : DockPanel
{
    private readonly StackPanel _rows = new();
    private readonly StackPanel _header = new() { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(8, 6) };
    private readonly HashSet<string> _expandedMore = new();
    private readonly List<Action> _refreshers = new();
    private Workspace? _ws;
    private Mop? _mop;
    private Window? _owner;

    /// <summary>Starts the geometry pick mode for the shown MOP.</summary>
    public Action<Mop>? EditGeometry { get; set; }

    /// <summary>Opens the tool library.</summary>
    public Action? ManageTools { get; set; }

    public MopInspector()
    {
        SetDock(_header, Dock.Top);
        Children.Add(_header);
        Children.Add(new ScrollViewer { Content = _rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
    }

    /// <summary>Shows `mop` (null clears the inspector); `owner` hosts the Save as preset dialog.</summary>
    public void Show(Workspace? ws, Mop? mop, Window? owner = null)
    {
        _ws = ws;
        _mop = mop;
        _owner = owner;
        _header.Children.Clear();
        if (ws is not null && mop is not null)
        {
            _header.Children.Add(Icons.Of("node.mop", 18));
            _header.Children.Add(new TextBlock { Text = PropertyRows.Spaced(mop.Type.ToString()) + " MOP", FontWeight = FontWeight.SemiBold });
        }
        Rebuild();
    }

    /// <summary>Re-reads every value and visibility; call after the document changed.</summary>
    public void Refresh()
    {
        foreach (var r in _refreshers) r();
    }

    private void Rebuild()
    {
        _rows.Children.Clear();
        _refreshers.Clear();
        if (_ws is null || _mop is null) return;
        foreach (var group in PropertyRows.For(_ws, _mop).GroupBy(r => r.Section))
        {
            var panel = new StackPanel();
            foreach (var row in group)
            {
                panel.Children.Add(Line(row));
                if (row.Name == "Preset") panel.Children.Add(PresetButtons());
            }
            if (group.Key == "Tool") panel.Children.Add(ManageLink());
            _rows.Children.Add(group.Key == "Header" ? panel : Section(group.Key, panel));
            if (group.Key == "Header") _rows.Children.Add(Section("Geometry", GeometryLine()));
        }
    }

    private Control GeometryLine()
    {
        var text = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var edit = new Button { Content = "Edit", FontSize = 12, Padding = new Thickness(8, 1), HorizontalAlignment = HorizontalAlignment.Right };
        ToolTip.SetTip(edit, "Pick the source shapes of this MOP in the view.");
        edit.Click += (_, _) => EditGeometry?.Invoke(_mop!);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(8, 3), Children = { text, edit } };
        Grid.SetColumn(edit, 1);
        void Read()
        {
            var d = _ws!.Drawing;
            var objects = _mop!.SourceIds(d).Count(id => d.FindEntity(id) is not null);
            var missing = _mop.MissingSources(d).Count + _mop.MissingGroups(d).Count;
            var summary = $"{objects} object{(objects == 1 ? "" : "s")}";
            if (_mop.GroupIds.Count > 0) summary += $", {_mop.GroupIds.Count} group{(_mop.GroupIds.Count == 1 ? "" : "s")}";
            text.Text = missing > 0 ? $"{summary}, {missing} missing" : summary;
            text.Use(TextBlock.ForegroundProperty, missing > 0 ? "Warning" : "Text");
        }
        Read();
        _refreshers.Add(Read);
        return row;
    }

    private Control ManageLink()
    {
        var link = new Button { Content = "Manage tools…", FontSize = 12, Padding = new Thickness(6, 1), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(4, 2) };
        ToolTip.SetTip(link, "Open the tool library.");
        link.Click += (_, _) => ManageTools?.Invoke();
        return link;
    }

    private Control Section(string title, Control content)
    {
        var more = title == "More";
        var label = new TextBlock { FontWeight = FontWeight.SemiBold, Margin = new Thickness(6, 3), FontSize = 12 };
        var box = new StackPanel { Children = { new Border { Child = label, Cursor = new Cursor(StandardCursorType.Hand) }.Use(Border.BackgroundProperty, "SurfaceRaised"), content } };
        void Update()
        {
            content.IsVisible = !more || _expandedMore.Contains("More");
            label.Text = (content.IsVisible ? "▾ " : "▸ ") + title;
            // A section whose rows are all hidden disappears.
            box.IsVisible = content is Panel p && p.Children.Any(c => c.IsVisible || more);
        }
        ((Border)box.Children[0]).PointerPressed += (_, _) =>
        {
            if (!more) return;
            if (!_expandedMore.Remove("More")) _expandedMore.Add("More");
            Update();
        };
        Update();
        _refreshers.Add(Update);
        return box;
    }

    private Control PresetButtons()
    {
        var save = new Button { Content = "Save as preset…", FontSize = 12, Padding = new Thickness(6, 1) };
        var update = new Button { Content = "Update preset", FontSize = 12, Padding = new Thickness(6, 1) };
        ToolTip.SetTip(save, "Store the values this MOP owns in a new preset and use it.");
        ToolTip.SetTip(update, "Write the values this MOP owns into its preset; they become inherited.");
        var error = new TextBlock { FontSize = 11, IsVisible = false, TextWrapping = TextWrapping.Wrap }.Use(TextBlock.ForegroundProperty, "Error");
        save.Click += async (_, _) => await SaveAsPreset(error);
        update.Click += (_, _) => Commit(() => _ws!.UpdatePreset(_mop!), error);
        return new StackPanel
        {
            Margin = new Thickness(4, 2, 4, 4),
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { save, update } }, error },
        };
    }

    private async Task SaveAsPreset(TextBlock error)
    {
        if (_owner is null || _ws is null || _mop is null) return;
        var name = await Dialogs.Ask(_owner, "Save as preset", "Preset name", _mop.Preset);
        if (string.IsNullOrWhiteSpace(name)) return;
        var libraries = _ws.Libraries.Presets;
        var library = libraries.Count == 0 ? null : libraries[0];
        if (libraries.Count > 1)
        {
            var pick = await Dialogs.Choose(_owner, "Save as preset", "Preset library", libraries.Select(l => l.Name).ToArray());
            if (pick < 0) return;
            library = libraries[pick];
        }
        Commit(() => _ws.SavePreset(_mop, library ?? _ws.AddPresetLibrary("User"), name.Trim()), error);
        Rebuild();
    }

    private Control Line(PropertyRow row)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(4, 1) };
        var dot = new TextBlock { Text = "●", FontSize = 10, Width = 12, VerticalAlignment = VerticalAlignment.Center, Cursor = new Cursor(StandardCursorType.Hand) };
        var name = new TextBlock { FontSize = 12, Text = row.Name, Width = 118, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        ToolTip.SetTip(name, row.Description);
        var label = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, name } };
        grid.Children.Add(label);
        var error = new TextBlock { FontSize = 11, IsVisible = false, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(130, 0, 4, 2) }.Use(TextBlock.ForegroundProperty, "Error");
        var editor = Editor(row, error);
        Grid.SetColumn(editor, 1);
        grid.Children.Add(editor);
        if (row.Unit != "")
        {
            var unit = new TextBlock { Text = row.Unit, FontSize = 11, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Use(TextBlock.ForegroundProperty, "TextMuted");
            Grid.SetColumn(unit, 2);
            grid.Children.Add(unit);
        }
        var line = new StackPanel { Children = { grid, error } };
        dot.PointerPressed += (_, _) => Commit(row.Reset!, error);
        void Mark()
        {
            line.IsVisible = row.IsShown;
            var own = row.IsExplicit;
            dot.IsVisible = row.Reset is not null && own;
            name.Use(TextBlock.ForegroundProperty, own ? "Accent" : "Text");
            dot.Use(TextBlock.ForegroundProperty, "Accent");
        }
        Mark();
        _refreshers.Add(Mark);
        return line;
    }

    private Control Editor(PropertyRow row, TextBlock error)
    {
        if (row.IsReadonly)
        {
            var t = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }.Use(TextBlock.ForegroundProperty, "TextMuted");
            void Read() => t.Text = row.Get();
            Read();
            _refreshers.Add(Read);
            return t;
        }
        switch (row.Kind)
        {
            case RowKind.Bool:
            {
                var c = new CheckBox { VerticalAlignment = VerticalAlignment.Center };
                var updating = false;
                void Read()
                {
                    updating = true;
                    c.IsChecked = row.Get() != "" && RowText.ParseBool(row.Get());
                    updating = false;
                }
                Read();
                _refreshers.Add(Read);
                c.IsCheckedChanged += (_, _) =>
                {
                    if (!updating) Commit(() => row.Set!(c.IsChecked == true ? "True" : "False"), error, Read);
                };
                return c;
            }
            case RowKind.Segmented:
            {
                var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                var buttons = row.Choices.Select(choice =>
                {
                    var b = new ToggleButton { Content = choice, FontSize = 12, Padding = new Thickness(8, 1), MinHeight = 22 };
                    b.Click += (_, _) => Commit(() => row.Set!(choice), error);
                    panel.Children.Add(b);
                    return b;
                }).ToList();
                void Read()
                {
                    foreach (var b in buttons) b.IsChecked = (string?)b.Content == row.Get();
                }
                Read();
                _refreshers.Add(Read);
                return panel;
            }
            case RowKind.Choice:
            {
                var c = new ComboBox { ItemsSource = row.Choices, HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 150, MinHeight = 22, Padding = new Thickness(4, 1), FontSize = 12 };
                var updating = false;
                void Read()
                {
                    updating = true;
                    c.SelectedItem = row.Get();
                    updating = false;
                }
                Read();
                _refreshers.Add(Read);
                c.SelectionChanged += (_, _) =>
                {
                    if (!updating && c.SelectedItem is string s) Commit(() => row.Set!(s), error, Read);
                };
                return c;
            }
            default:
            {
                var box = new TextBox { Width = 150, HorizontalAlignment = HorizontalAlignment.Right, TextAlignment = TextAlignment.Right, Padding = new Thickness(4, 1), MinHeight = 22, FontSize = 12 };
                void Read()
                {
                    if (!box.IsFocused && !error.IsVisible) box.Text = Text(row);
                    box.PlaceholderText = row.Placeholder?.Invoke() ?? "";
                }
                Read();
                _refreshers.Add(Read);
                void Apply()
                {
                    if ((box.Text ?? "") == (Text(row))) { error.IsVisible = false; return; }
                    Commit(() => row.Set!(box.Text ?? ""), error); // empty text resets; invalid text stays for correction
                }
                box.LostFocus += (_, _) => Apply();
                box.KeyDown += (_, e) =>
                {
                    if (e.Key == Key.Enter) { Apply(); e.Handled = true; }
                    else if (e.Key == Key.Escape) { error.IsVisible = false; Read(); e.Handled = true; }
                };
                return box;
            }
        }
    }

    /// <summary>Text of the input: the value when the row is own or cannot inherit, empty (placeholder shows) otherwise.</summary>
    private static string Text(PropertyRow row) => row.IsOwn is null || row.IsExplicit ? row.Get() : "";

    private static void Commit(Action edit, TextBlock error, Action? revert = null)
    {
        try
        {
            edit();
            error.IsVisible = false;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException)
        {
            error.Text = e.Message;
            error.IsVisible = true;
            revert?.Invoke();
        }
    }
}
