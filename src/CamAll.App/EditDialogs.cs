// WHAT: The edit dialogs that need more than one value (cad-editing.md): Resize (per axis size and
// percent), Align (per axis reference point and target) and the Transform matrix editor.
// HOW: Plain Avalonia windows built in code. Resize and Align apply through EditCommands and stay
// open so several steps can be combined; the matrix editor returns the composed matrix.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using CamAll.Core.Session;

namespace CamAll.App;

public static class EditDialogs
{
    private static TextBox Box(string text = "", double width = 90) => new() { Text = text, Width = width, VerticalContentAlignment = VerticalAlignment.Center };

    private static Window NewWindow(string title) => new()
    {
        Title = title, SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false,
    };

    private static Button Action(string text, Action click)
    {
        var b = new Button { Content = text, MinWidth = 70 };
        b.Click += (_, _) => click();
        return b;
    }

    private static string N(double v) => RowText.Number(Math.Round(v, 6));

    /// <summary>Resize dialog (Ctrl+E): one row per axis with original size, new size and percent.</summary>
    public static async Task Resize(Window owner, Workspace ws)
    {
        var targets = ws.Selection.ToList();
        var window = NewWindow("Resize");
        var use = new[] { new CheckBox { IsChecked = true, Content = "X" }, new CheckBox { IsChecked = true, Content = "Y" }, new CheckBox { IsChecked = false, Content = "Z" } };
        var original = new[] { new TextBlock(), new TextBlock(), new TextBlock() };
        var size = new[] { Box(), Box(), Box() };
        var percent = new[] { Box("100"), Box("100"), Box("100") };
        var aspect = new CheckBox { Content = "Preserve aspect ratio", IsChecked = true };
        var sizes = new double[3];
        var busy = false;

        void Reload()
        {
            var box = EditCommands.ExtentsOf(ws, targets.Select(e => ws.Drawing.FindEntity(e.Id) ?? e));
            sizes = new[] { box.Width, box.Height, box.Depth };
            for (var i = 0; i < 3; i++)
            {
                original[i].Text = N(sizes[i]);
                size[i].Text = N(sizes[i]);
                percent[i].Text = "100";
                size[i].IsEnabled = percent[i].IsEnabled = sizes[i] > 1e-12;
            }
        }

        void SetPercent(int axis, double value)
        {
            percent[axis].Text = N(value);
            size[axis].Text = N(sizes[axis] * value / 100);
        }

        void Changed(int axis, bool fromSize)
        {
            if (busy) return;
            busy = true;
            try
            {
                var value = RowText.ParseNumber((fromSize ? size[axis] : percent[axis]).Text ?? "");
                var pct = fromSize ? (sizes[axis] > 0 ? value / sizes[axis] * 100 : 100) : value;
                SetPercent(axis, pct);
                if (aspect.IsChecked == true)
                    for (var i = 0; i < 3; i++)
                        if (i != axis && use[i].IsChecked == true && sizes[i] > 1e-12) SetPercent(i, pct);
            }
            catch (FormatException) { }
            finally { busy = false; }
        }

        for (var i = 0; i < 3; i++)
        {
            var axis = i;
            size[i].LostFocus += (_, _) => Changed(axis, true);
            percent[i].LostFocus += (_, _) => Changed(axis, false);
        }

        void Apply()
        {
            var f = new double[3];
            for (var i = 0; i < 3; i++)
            {
                f[i] = 1;
                if (use[i].IsChecked == true && sizes[i] > 1e-12)
                    try { f[i] = RowText.ParseNumber(percent[i].Text ?? "100") / 100; }
                    catch (FormatException) { ws.Log(Severity.Error, "Resize: percent is not a number."); return; }
            }
            if (f.Any(v => v <= 0)) { ws.Log(Severity.Error, "Resize: percent must be positive."); return; }
            EditCommands.Resize(ws, ws.Selection.ToList().Count > 0 ? ws.Selection.ToList() : targets, f[0], f[1], f[2]);
            targets = ws.Selection.ToList();
            Reload();
        }

        void SetAll(double value)
        {
            for (var i = 0; i < 3; i++) SetPercent(i, value);
        }

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"), ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 6 };
        string[] heads = { "Axis", "Original size", "New size", "Percent" };
        for (var c = 0; c < 4; c++) grid.Children.Add(Cell(new TextBlock { Text = heads[c], FontWeight = Avalonia.Media.FontWeight.Bold }, 0, c));
        for (var i = 0; i < 3; i++)
        {
            grid.Children.Add(Cell(use[i], i + 1, 0));
            grid.Children.Add(Cell(original[i], i + 1, 1));
            grid.Children.Add(Cell(size[i], i + 1, 2));
            grid.Children.Add(Cell(percent[i], i + 1, 3));
        }
        Reload();
        window.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 10,
            Children =
            {
                grid, aspect,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 6,
                    Children = { Action("100%", () => SetAll(100)), Action("mm to inches", () => SetAll(100 / 25.4)), Action("inches to mm", () => SetAll(2540)) },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Action("Apply", Apply), Action("Close", window.Close) },
                },
            },
        };
        await window.ShowDialog(owner);
    }

    private static Control Cell(Control c, int row, int col)
    {
        Grid.SetRow(c, row);
        Grid.SetColumn(c, col);
        c.VerticalAlignment = VerticalAlignment.Center;
        return c;
    }

    /// <summary>Align dialog (Ctrl+L): per axis the extents point (None, Min, Center, Max) and its target coordinate.</summary>
    public static async Task Align(Window owner, Workspace ws)
    {
        var window = NewWindow("Align");
        var points = new[] { new ComboBox(), new ComboBox(), new ComboBox() };
        var targets = new[] { Box("0"), Box("0"), Box("0") };
        foreach (var p in points)
        {
            p.ItemsSource = Enum.GetNames<AlignPoint>();
            p.SelectedIndex = 0;
            p.MinWidth = 100;
        }
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"), ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 6 };
        string[] heads = { "Axis", "Align", "To" };
        for (var c = 0; c < 3; c++) grid.Children.Add(Cell(new TextBlock { Text = heads[c], FontWeight = Avalonia.Media.FontWeight.Bold }, 0, c));
        string[] axes = { "X", "Y", "Z" };
        for (var i = 0; i < 3; i++)
        {
            grid.Children.Add(Cell(new TextBlock { Text = axes[i] }, i + 1, 0));
            grid.Children.Add(Cell(points[i], i + 1, 1));
            grid.Children.Add(Cell(targets[i], i + 1, 2));
        }

        void Apply()
        {
            try
            {
                (AlignPoint, double) Axis(int i) => (Enum.Parse<AlignPoint>((string)points[i].SelectedItem!), RowText.ParseNumber(targets[i].Text ?? "0"));
                EditCommands.Align(ws, ws.Selection.ToList(), Axis(0), Axis(1), Axis(2));
            }
            catch (FormatException) { ws.Log(Severity.Error, "Align: target is not a number."); }
        }

        window.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 10,
            Children =
            {
                grid,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Action("Apply", Apply), Action("Close", window.Close) },
                },
            },
        };
        await window.ShowDialog(owner);
    }

    /// <summary>Transform matrix editor: composes Rotate, Scale and Translate steps; null when cancelled.</summary>
    public static async Task<Matrix4?> MatrixEditor(Window owner, Matrix4 start)
    {
        var current = start;
        Matrix4? result = null;
        var window = NewWindow("Transform");
        var cells = Enumerable.Range(0, 16).Select(_ => new TextBlock { MinWidth = 70, TextAlignment = Avalonia.Media.TextAlignment.Right }).ToArray();
        var operation = new ComboBox { ItemsSource = new[] { "Rotate", "Scale", "Translate" }, SelectedIndex = 0, MinWidth = 100 };
        var axis = new ComboBox { ItemsSource = new[] { "X", "Y", "Z" }, SelectedIndex = 2, MinWidth = 60 };
        var amount = Box("0");
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"), ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto"), ColumnSpacing = 6 };
        for (var i = 0; i < 16; i++) grid.Children.Add(Cell(cells[i], i / 4, i % 4));

        void Show()
        {
            for (var i = 0; i < 16; i++) cells[i].Text = N(current[i / 4, i % 4]);
        }

        void Apply()
        {
            double v;
            try { v = RowText.ParseNumber(amount.Text ?? "0"); }
            catch (FormatException) { return; }
            var a = axis.SelectedIndex;
            var m = operation.SelectedIndex switch
            {
                0 => a == 0 ? Matrix4.RotationX(v) : a == 1 ? Matrix4.RotationY(v) : Matrix4.RotationZ(v),
                1 => Matrix4.Scale(a == 0 ? v : 1, a == 1 ? v : 1, a == 2 ? v : 1),
                _ => Matrix4.Translation(a == 0 ? v : 0, a == 1 ? v : 0, a == 2 ? v : 0),
            };
            current = m * current;
            Show();
        }

        Show();
        window.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 10,
            Children =
            {
                grid,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { operation, axis, amount, Action("Apply", Apply), Action("Identity", () => { current = Matrix4.Identity; Show(); }) } },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { Action("OK", () => { result = current; window.Close(); }), Action("Cancel", window.Close) },
                },
            },
        };
        await window.ShowDialog(owner);
        return result;
    }
}
