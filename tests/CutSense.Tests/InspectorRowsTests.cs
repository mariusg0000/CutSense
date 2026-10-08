// WHAT: Tests of the Inspector row helpers (ui-workspace.md, Inspector): name filter, multi-selection
// merge and the persisted panel state.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Tests;

public class InspectorRowsTests
{
    private static (Workspace Ws, CircleEntity A, CircleEntity B) TwoCircles(double da, double db)
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        var a = new CircleEntity { Center = new Point3(0, 0, 0), Diameter = da };
        var b = new CircleEntity { Center = new Point3(5, 0, 0), Diameter = db };
        ws.AddEntity(a);
        ws.AddEntity(b);
        return (ws, a, b);
    }

    [Fact]
    public void Filter_MatchesNameOrCategory_IgnoringCase()
    {
        var (ws, a, _) = TwoCircles(10, 10);
        var rows = PropertyRows.For(ws, a);
        var hits = PropertyRows.Filter(rows, "diam").ToList();
        Assert.NotEmpty(hits);
        Assert.All(hits, r => Assert.True(r.Name.Contains("diam", StringComparison.OrdinalIgnoreCase) || r.Category.Contains("diam", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(rows.Count, PropertyRows.Filter(rows, "  ").Count());
    }

    [Fact]
    public void Common_BlankWhereValuesDiffer_AndEditAppliesToAll()
    {
        var (ws, a, b) = TwoCircles(10, 20);
        var merged = PropertyRows.Common(new[] { PropertyRows.For(ws, a), PropertyRows.For(ws, b) });
        var diameter = merged.Single(r => r.Name == "Diameter");
        Assert.Equal("", diameter.Get());
        diameter.Set!("7");
        Assert.Equal(7, a.Diameter);
        Assert.Equal(7, b.Diameter);
        Assert.Equal("7", diameter.Get());
    }

    [Fact]
    public void PanelState_SurvivesJsonRoundTrip()
    {
        var o = new Options { ActiveWorkspace = 2, ProjectPanelOpen = false, ProjectPanelWidth = 222, PropertiesPanelOpen = false, PropertiesPanelWidth = 333, MessagesOpen = true, MessagesHeight = 144, WindowX = 12, WindowY = 34, WindowWidth = 1111, WindowHeight = 777, WindowMaximized = true };
        var back = Options.FromJson(o.ToJson());
        Assert.Equal(2, back.ActiveWorkspace);
        Assert.Equal((false, 222.0, false, 333.0, true, 144.0), (back.ProjectPanelOpen, back.ProjectPanelWidth, back.PropertiesPanelOpen, back.PropertiesPanelWidth, back.MessagesOpen, back.MessagesHeight));
        Assert.Equal((12, 34, 1111, 777, true), (back.WindowX, back.WindowY, back.WindowWidth, back.WindowHeight, back.WindowMaximized));
    }

    [Fact]
    public void ObsoletePanelKeys_AreIgnored()
    {
        var back = Options.FromJson("{\"ActivePanel\":\"Libraries\",\"SidePanelWidth\":333,\"ProjectPanelWidth\":200}");
        Assert.Equal(200, back.ProjectPanelWidth);
        Assert.Equal(340, back.PropertiesPanelWidth);
    }
}
