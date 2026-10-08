// WHAT: Speeds and feeds calculator dialog (utilities-tools.md): six fields and five buttons, each
// button computes one field from the others. Nothing is written back to the MOP.
// HOW: Fields are plain text boxes parsed with the invariant culture; formulas live in Core SpeedsFeeds.
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using CutSense.Core.Cam;
using CutSense.Core.Model;

namespace CutSense.App;

public static class SpeedsFeedsDialog
{
    public static async Task Show(Window owner, Units units, SpeedsFeedsValues start)
    {
        var mm = units == Units.Mm;
        var window = new Window { Title = "Speeds and feeds", Width = 520, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var flutes = Box(start.Flutes);
        var diameter = Box(start.Diameter);
        var tooth = Box(start.ToothLoading);
        var speed = Box(start.SurfaceSpeed > 0 ? start.SurfaceSpeed : start.Rpm > 0 ? SpeedsFeeds.SurfaceSpeed(units, start.Rpm, start.Diameter) : 0);
        var feed = Box(start.Feedrate);
        var rpm = Box(start.Rpm);

        double Num(TextBox b) => double.TryParse(b.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
        int Flutes() => (int)Num(flutes);
        void Set(TextBox b, double? v) { if (v is { } x) b.Text = Format(x); }

        var grid = new Grid { RowSpacing = 6, ColumnSpacing = 8, ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,*") };
        void Row(int row, string label, TextBox box, string? button, string formula, Action? click)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var text = new TextBlock { Text = label, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            Grid.SetRow(text, row); Grid.SetColumn(text, 0); grid.Children.Add(text);
            Grid.SetRow(box, row); Grid.SetColumn(box, 1); grid.Children.Add(box);
            if (button is null) return;
            var b = Dialogs.Btn(button, click!);
            b.MinWidth = 36;
            Grid.SetRow(b, row); Grid.SetColumn(b, 2); grid.Children.Add(b);
            var f = new TextBlock { Text = formula, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }.Use(TextBlock.ForegroundProperty, "TextMuted");
            Grid.SetRow(f, row); Grid.SetColumn(f, 3); grid.Children.Add(f);
        }
        Row(0, "Num flutes", flutes, null, "", null);
        Row(1, "Diameter", diameter, null, "", null);
        Row(2, "Tooth Loading", tooth, "1", "Feedrate / (RPM x Flutes)", () => Set(tooth, SpeedsFeeds.ToothLoading(Num(feed), Num(rpm), Flutes())));
        Row(3, mm ? "Surface Speed (m/min)" : "Surface Speed (ft/min)", speed, "2", "RPM x pi x Diameter / " + (mm ? "1000" : "12"), () => Set(speed, SpeedsFeeds.SurfaceSpeed(units, Num(rpm), Num(diameter))));
        Row(4, mm ? "Feedrate (mm/min)" : "Feedrate (in/min)", feed, "3", "RPM x Tooth Loading x Flutes", () => Set(feed, SpeedsFeeds.Feedrate(Num(rpm), Num(tooth), Flutes())));
        Row(5, "RPM", rpm, "4", "Feedrate / (Tooth Loading x Flutes)", () => Set(rpm, SpeedsFeeds.RpmFromFeed(Num(feed), Num(tooth), Flutes())));
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var fromSpeed = Dialogs.Btn("5", () => Set(rpm, SpeedsFeeds.RpmFromSpeed(units, Num(speed), Num(diameter))));
        fromSpeed.MinWidth = 36;
        Grid.SetRow(fromSpeed, 6); Grid.SetColumn(fromSpeed, 2); grid.Children.Add(fromSpeed);
        var f5 = new TextBlock { Text = "Surface Speed x " + (mm ? "1000" : "12") + " / (pi x Diameter)", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }.Use(TextBlock.ForegroundProperty, "TextMuted");
        Grid.SetRow(f5, 6); Grid.SetColumn(f5, 3); grid.Children.Add(f5);

        Dialogs.Frame(window, "Values are rough guidelines; nothing is written back to the operation.", grid, Dialogs.Btn("Close", window.Close, primary: true));
        await window.ShowDialog(owner);
    }

    private static TextBox Box(double v) => new() { Text = Format(v) };

    private static string Format(double v) => Math.Round(v, 4).ToString(CultureInfo.InvariantCulture);
}
