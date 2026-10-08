// WHAT: The non-modal Libraries window (ui-stages.md, Project and Properties panels): the system tree (Configuration, Presets,
// Tool Libraries, ...) on the left and its property grid on the right.
// HOW: One instance, created on first use with the controls built by BuildSystemTree; closing hides it so
// the tree and its selection survive. Opened by tools.libraries and the settings menu.
using Avalonia.Controls;
using CutSense.Core.Model;

namespace CutSense.App;

public sealed class LibrariesWindow : Window
{
    public LibrariesWindow(Control tree, Control grid)
    {
        Title = "Libraries";
        Width = 900;
        Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("280,4,*") };
        var splitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns }.Use(GridSplitter.BackgroundProperty, "Divider");
        Grid.SetColumn(splitter, 1);
        Grid.SetColumn(grid, 2);
        body.Children.Add(tree);
        body.Children.Add(splitter);
        body.Children.Add(grid);
        Content = body;
        this.Use(BackgroundProperty, "Background").Use(ForegroundProperty, "Text");
        Closing += (_, e) =>
        {
            if (!ForceClose) { e.Cancel = true; Hide(); }
        };
    }

    /// <summary>Set when the main window closes, so the hidden window does not keep the application alive.</summary>
    public bool ForceClose { get; set; }
}
