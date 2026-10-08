// WHAT: The Inspector (ui-workspace.md, Inspector): shows the rows of the selection under a header (icon,
// object type, name), with a search field, a toolbar (sort, Basic/Advanced, help), collapsible
// categories (state remembered per object type) and a help area for the focused row.
// HOW: Rows come from Core (PropertyRows.For or Options.Rows) and carry text getters/setters, so this
// control only maps RowKind to an editor. An edit is committed on Enter or focus loss; invalid text
// is reverted and reported through `Error`. Refresh re-reads the values without rebuilding the
// editors (so typing is not interrupted by the change events of other edits); rows of MOPs also get
// a Default/Auto/Value state menu, an accent name and a reset button while they hold an explicit
// value, and the style that supplies an inherited value as a muted hint. A rejected edit keeps the
// typed text and shows the error under the row until it is corrected or Esc reverts it.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CamAll.Core.Model;
using CamAll.Core.Session;

namespace CamAll.App;

public sealed class PropertyGrid : DockPanel
{
    private readonly StackPanel _rows = new();
    private readonly TextBlock _help = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6), FontSize = 12 };
    private readonly ToggleButton _advanced = new() { Content = "Advanced" };
    private readonly ToggleButton _sort = new() { Content = "A-Z" };
    private readonly ToggleButton _helpToggle = new() { Content = "Help", IsChecked = true };
    private readonly TextBox _search = new() { PlaceholderText = "Filter properties", Margin = new Thickness(4, 4, 4, 0) };
    private readonly StackPanel _header = new() { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(8, 6) };
    private readonly HashSet<(string Type, string Category)> _collapsed = new();
    private readonly List<Action> _refreshers = new();
    private Func<List<PropertyRow>>? _source;
    private string _type = "";

    public PropertyGrid()
    {
        var top = new StackPanel { Children = { _header, _search } };
        SetDock(top, Dock.Top);
        Children.Add(top);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(4) };
        toolbar.Children.Add(_sort);
        toolbar.Children.Add(_advanced);
        toolbar.Children.Add(_helpToggle);
        SetDock(toolbar, Dock.Top);
        Children.Add(toolbar);
        var helpBox = new Border
        {
            Child = _help,
            Height = 70,
            BorderThickness = new Thickness(0, 1, 0, 0),
        }.Use(Border.BorderBrushProperty, "Divider");
        SetDock(helpBox, Dock.Bottom);
        Children.Add(helpBox);
        Children.Add(new ScrollViewer { Content = _rows, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        _advanced.IsCheckedChanged += (_, _) => Rebuild();
        _sort.IsCheckedChanged += (_, _) => Rebuild();
        _search.TextChanged += (_, _) => Rebuild();
        _helpToggle.IsCheckedChanged += (_, _) => helpBox.IsVisible = _helpToggle.IsChecked == true;
    }

    /// <summary>Shows the rows built by `source` (null clears the grid) under a header naming the object.</summary>
    public void Show(Func<List<PropertyRow>>? source, string type = "", string name = "", string icon = "node.entity")
    {
        _source = source;
        _type = type;
        _header.Children.Clear();
        if (source is not null)
        {
            _header.Children.Add(Icons.Of(icon, 18));
            _header.Children.Add(new TextBlock { Text = type, FontWeight = FontWeight.SemiBold });
            _header.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis }.Use(TextBlock.ForegroundProperty, "TextMuted"));
        }
        Rebuild();
    }

    /// <summary>Re-reads every value; call after the document changed.</summary>
    public void Refresh()
    {
        foreach (var r in _refreshers) r();
    }

    private void Rebuild()
    {
        _rows.Children.Clear();
        _refreshers.Clear();
        _help.Text = "";
        if (_source is null) return;
        var rows = _source();
        var shown = PropertyRows.Filter(PropertyRows.Visible(rows, _advanced.IsChecked == true), _search.Text ?? "").ToList();
        if (_sort.IsChecked == true)
        {
            foreach (var r in shown.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)) _rows.Children.Add(Line(r));
            return;
        }
        foreach (var group in shown.GroupBy(r => r.Category))
        {
            var panel = new StackPanel();
            foreach (var r in group) panel.Children.Add(Line(r));
            _rows.Children.Add(Category(group.Key, panel));
        }
    }

    private Control Category(string title, Control content)
    {
        var key = (_type, title);
        var label = new TextBlock { FontWeight = FontWeight.SemiBold, Margin = new Thickness(6, 3), FontSize = 12 };
        void Update()
        {
            content.IsVisible = !_collapsed.Contains(key);
            label.Text = (content.IsVisible ? "\u25be " : "\u25b8 ") + title;
        }
        Update();
        var header = new Border { Child = label, Cursor = new Cursor(StandardCursorType.Hand) }.Use(Border.BackgroundProperty, "SurfaceRaised");
        header.PointerPressed += (_, _) =>
        {
            if (!_collapsed.Remove(key)) _collapsed.Add(key);
            Update();
        };
        return new StackPanel { Children = { header, content } };
    }

    private Control Line(PropertyRow row)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("110,*,Auto,Auto"), Margin = new Thickness(4, 1) };
        var name = new TextBlock { FontSize = 12, Text = row.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(name, row.Description);
        grid.Children.Add(name);
        var error = new TextBlock { FontSize = 11, IsVisible = false, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(114, 0, 4, 2) }.Use(TextBlock.ForegroundProperty, "Error");
        var editor = Editor(row, error);
        Grid.SetColumn(editor, 1);
        grid.Children.Add(editor);
        if (row.HasState)
        {
            var state = StateButton(row, error);
            grid.Children.Add(state);
            var reset = ResetButton(row, error);
            grid.Children.Add(reset);
            void Mark()
            {
                var explicitValue = row.IsExplicit;
                reset.IsVisible = explicitValue;
                if (explicitValue) name.Use(TextBlock.ForegroundProperty, "Accent");
                else name.Use(TextBlock.ForegroundProperty, "Text");
            }
            Mark();
            _refreshers.Add(Mark);
        }
        grid.PointerPressed += (_, _) => _help.Text = $"{row.Name}: {row.Description}";
        editor.GotFocus += (_, _) => _help.Text = $"{row.Name}: {row.Description}";
        var line = new StackPanel { Children = { grid } };
        if (row.HasState && row.Inherited is { } source)
        {
            var hint = new TextBlock { FontSize = 11, Margin = new Thickness(114, 0, 4, 1) }.Use(TextBlock.ForegroundProperty, "TextMuted");
            void Hint()
            {
                hint.Text = row.GetState!() == PropState.Default ? "from " + source().TrimEnd(':', ' ') : "";
                hint.IsVisible = hint.Text != "";
            }
            Hint();
            _refreshers.Add(Hint);
            line.Children.Add(hint);
        }
        line.Children.Add(error);
        return line;
    }

    private Button ResetButton(PropertyRow row, TextBlock error)
    {
        var button = new Button { Content = Icons.Of("field.reset", 14), Padding = new Thickness(3, 1), MinHeight = 0, MinWidth = 0 };
        button.Classes.Add("subtle");
        Grid.SetColumn(button, 3);
        ToolTip.SetTip(button, "Reset to the inherited value");
        button.Click += (_, _) => Commit(() => row.SetState!(PropState.Default), error);
        return button;
    }

    private Button StateButton(PropertyRow row, TextBlock error)
    {
        var button = new Button { Padding = new Thickness(4, 0), FontSize = 11, MinWidth = 52 };
        Grid.SetColumn(button, 2);
        void Update() => button.Content = row.GetState!().ToString();
        Update();
        _refreshers.Add(Update);
        var menu = new ContextMenu();
        foreach (var state in Enum.GetValues<PropState>().Where(s => s != PropState.Value))
        {
            var s = state;
            var item = new MenuItem { Header = s.ToString() };
            item.Click += (_, _) => Commit(() => row.SetState!(s), error);
            menu.Items.Add(item);
        }
        button.ContextMenu = menu;
        button.Click += (_, _) => menu.Open(button);
        ToolTip.SetTip(button, "Default: from the style. Auto: computed. A typed value is stored as Value.");
        return button;
    }

    private Control Editor(PropertyRow row, TextBlock error)
    {
        if (row.IsReadonly)
        {
            var t = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }.Use(TextBlock.ForegroundProperty, "TextMuted");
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
            case RowKind.Choice:
            {
                var c = new ComboBox { ItemsSource = row.Choices, HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 22, Padding = new Thickness(4, 1), FontSize = 12 };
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
                var multi = row.Kind == RowKind.MultiLine;
                var box = new TextBox { AcceptsReturn = multi, Height = multi ? 60 : double.NaN, TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap, Padding = new Thickness(4, 1), MinHeight = 22, FontSize = 12 };
                void Read()
                {
                    if (!box.IsFocused && !error.IsVisible) box.Text = row.Get();
                    if (row.HasState && row.GetState!() == PropState.Default) box.Use(TextBox.ForegroundProperty, "TextMuted");
                    else box.ClearValue(TextBox.ForegroundProperty);
                }
                Read();
                _refreshers.Add(Read);
                void Apply()
                {
                    if (box.Text == row.Get()) { error.IsVisible = false; return; }
                    Commit(() => row.Set!(box.Text ?? ""), error); // keeps the typed text so it can be corrected
                }
                box.LostFocus += (_, _) => Apply();
                box.KeyDown += (_, e) =>
                {
                    if (e.Key == Key.Enter && !multi) { Apply(); e.Handled = true; }
                    else if (e.Key == Key.Escape) { error.IsVisible = false; box.Text = row.Get(); e.Handled = true; }
                };
                return box;
            }
        }
    }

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
