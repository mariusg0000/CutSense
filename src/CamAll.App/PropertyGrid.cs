// WHAT: The property grid (ui-workspace.md, Drawing tab): shows the rows of one object grouped by
// category with a toolbar (sort, Basic/Advanced, help) and a help panel for the selected row.
// HOW: Rows come from Core (PropertyRows.For or Options.Rows) and carry text getters/setters, so this
// control only maps RowKind to an editor. An edit is committed on Enter or focus loss; invalid text
// is reverted and reported through `Error`. Refresh re-reads the values without rebuilding the
// editors (so typing is not interrupted by the change events of other edits); rows of MOPs also get
// a Default/Auto/Value state menu and the name of the style that supplies an inherited value.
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
    private readonly List<Action> _refreshers = new();
    private Func<List<PropertyRow>>? _source;

    public PropertyGrid()
    {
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
        _helpToggle.IsCheckedChanged += (_, _) => helpBox.IsVisible = _helpToggle.IsChecked == true;
    }

    /// <summary>Called with the message when an edit is rejected.</summary>
    public event Action<string>? Error;

    /// <summary>Shows the rows built by `source` (null clears the grid).</summary>
    public void Show(Func<List<PropertyRow>>? source)
    {
        _source = source;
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
        var shown = PropertyRows.Visible(rows, _advanced.IsChecked == true).ToList();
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

    private static Control Category(string title, Control content)
    {
        var label = new TextBlock { Text = "\u25be " + title, FontWeight = FontWeight.SemiBold, Margin = new Thickness(6, 3), FontSize = 12 };
        var header = new Border { Child = label, Cursor = new Cursor(StandardCursorType.Hand) }.Use(Border.BackgroundProperty, "SurfaceRaised");
        header.PointerPressed += (_, _) =>
        {
            content.IsVisible = !content.IsVisible;
            label.Text = (content.IsVisible ? "\u25be " : "\u25b8 ") + title;
        };
        return new StackPanel { Children = { header, content } };
    }

    private Control Line(PropertyRow row)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("110,*,Auto"), Margin = new Thickness(4, 1) };
        var name = new TextBlock { FontSize = 12, Text = row.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(name, row.Description);
        grid.Children.Add(name);
        var editor = Editor(row);
        Grid.SetColumn(editor, 1);
        grid.Children.Add(editor);
        if (row.HasState) grid.Children.Add(StateButton(row));
        grid.PointerPressed += (_, _) => _help.Text = $"{row.Name}: {row.Description}";
        editor.GotFocus += (_, _) => _help.Text = $"{row.Name}: {row.Description}";
        return grid;
    }

    private Button StateButton(PropertyRow row)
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
            item.Click += (_, _) => Commit(() => row.SetState!(s));
            menu.Items.Add(item);
        }
        button.ContextMenu = menu;
        button.Click += (_, _) => menu.Open(button);
        ToolTip.SetTip(button, "Default: from the style. Auto: computed. A typed value is stored as Value.");
        return button;
    }

    private Control Editor(PropertyRow row)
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
                    c.IsChecked = RowText.ParseBool(row.Get());
                    updating = false;
                }
                Read();
                _refreshers.Add(Read);
                c.IsCheckedChanged += (_, _) =>
                {
                    if (!updating) Commit(() => row.Set!(c.IsChecked == true ? "True" : "False"), Read);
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
                    if (!updating && c.SelectedItem is string s) Commit(() => row.Set!(s), Read);
                };
                return c;
            }
            default:
            {
                var multi = row.Kind == RowKind.MultiLine;
                var box = new TextBox { AcceptsReturn = multi, Height = multi ? 60 : double.NaN, TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap, Padding = new Thickness(4, 1), MinHeight = 22, FontSize = 12 };
                void Read()
                {
                    if (!box.IsFocused) box.Text = row.Get();
                    if (row.HasState && row.GetState!() == PropState.Default) box.Use(TextBox.ForegroundProperty, "TextMuted");
                    else box.ClearValue(TextBox.ForegroundProperty);
                }
                Read();
                _refreshers.Add(Read);
                void Apply()
                {
                    if (box.Text == row.Get()) return;
                    Commit(() => row.Set!(box.Text ?? ""), () => box.Text = row.Get());
                }
                box.LostFocus += (_, _) => Apply();
                box.KeyDown += (_, e) =>
                {
                    if (e.Key == Key.Enter && !multi) { Apply(); e.Handled = true; }
                    else if (e.Key == Key.Escape) { box.Text = row.Get(); e.Handled = true; }
                };
                if (row.Inherited is { } source && row.HasState) box.PointerEntered += (_, _) => ToolTip.SetTip(box, source());
                return box;
            }
        }
    }

    private void Commit(Action edit, Action? revert = null)
    {
        try { edit(); }
        catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException)
        {
            Error?.Invoke(e.Message);
            revert?.Invoke();
        }
    }
}
