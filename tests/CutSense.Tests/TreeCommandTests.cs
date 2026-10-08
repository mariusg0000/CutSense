// WHAT: Tests of drawing tree operations and point list generators, from the acceptance criteria of
// document-model.md (layers, clipboard, MOP order) and cad-entities.md (Point list generators).
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class TreeCommandTests
{
    private static Workspace Make()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        return ws;
    }

    private static CircleEntity Circle(double x, double d) => new() { Center = new Point3(x, 0, 0), Diameter = d };

    [Fact]
    public void AddLayer_BecomesActiveAndUndoes()
    {
        var ws = Make();
        var first = ws.Drawing.ActiveLayer;
        var layer = TreeCommands.AddLayer(ws, "Tabs");
        Assert.Same(layer, ws.Drawing.ActiveLayer);
        ws.UndoLast();
        Assert.Same(first, ws.Drawing.ActiveLayer);
        Assert.Single(ws.Drawing.Layers);
    }

    [Fact]
    public void HideAllBut_ThenShowAll_AndUndo()
    {
        var ws = Make();
        var a = ws.Drawing.Layers[0];
        var b = TreeCommands.AddLayer(ws, "B");
        TreeCommands.HideAllBut(ws, b);
        Assert.False(a.Visible);
        Assert.True(b.Visible);
        TreeCommands.ShowAll(ws);
        Assert.True(a.Visible);
        ws.UndoLast();
        Assert.False(a.Visible);
    }

    [Fact]
    public void MoveToLayer_KeepsIdsSoMopsStillFindTheEntity()
    {
        var ws = Make();
        var c = Circle(0, 10);
        ws.AddEntity(c);
        var mop = ws.AddMop(MopType.Profile, new[] { c });
        var other = TreeCommands.AddLayer(ws, "Other");
        TreeCommands.MoveToLayer(ws, new[] { c }, other);
        Assert.Contains(c, other.Entities);
        Assert.Empty(ws.Drawing.Layers[0].Entities);
        Assert.Same(c, ws.Drawing.FindEntity(mop.PrimitiveIds[0]));
        ws.UndoLast();
        Assert.Contains(c, ws.Drawing.Layers[0].Entities);
    }

    [Fact]
    public void Rename_Undoes_AndRejectsEmptyName()
    {
        var ws = Make();
        var c = Circle(0, 10);
        ws.AddEntity(c);
        var mop = ws.AddMop(MopType.Profile, new[] { c });
        TreeCommands.Rename(ws, mop, "Outline");
        Assert.Equal("Outline", mop.Name);
        ws.UndoLast();
        Assert.Equal("Profile1", mop.Name);
        Assert.Throws<ArgumentException>(() => TreeCommands.Rename(ws, mop, " "));
    }

    [Fact]
    public void MoveMop_BetweenPartsAndNudge_ChangeTheOrder()
    {
        var ws = Make();
        var c = Circle(0, 10);
        ws.AddEntity(c);
        var m1 = ws.AddMop(MopType.Profile, new[] { c });
        var m2 = ws.AddMop(MopType.Pocket, new[] { c });
        var part1 = ws.Drawing.Machining.Parts[0];
        TreeCommands.Nudge(ws, m2, -1);
        Assert.Equal(new[] { m2, m1 }, part1.Mops);
        var part2 = TreeCommands.AddPart(ws);
        TreeCommands.MoveMop(ws, m1, part2, 0);
        Assert.Equal(new[] { m2 }, part1.Mops);
        Assert.Equal(new[] { m1 }, part2.Mops);
        ws.UndoLast();
        Assert.Equal(new[] { m2, m1 }, part1.Mops);
    }

    [Fact]
    public void CopyPasteMops_GivesEqualMop_AndPasteFormatKeepsNameAndSources()
    {
        var ws = Make();
        var a = Circle(0, 10);
        var b = Circle(30, 10);
        ws.AddEntity(a);
        ws.AddEntity(b);
        var source = ws.AddMop(MopType.Profile, new[] { a });
        source.Properties.SetValue(MopProp.DepthIncrement, 0.5);
        source.Properties.SetValue(MopProp.InsideOutside, "Inside");
        var target = ws.AddMop(MopType.Profile, new[] { b });
        target.Name = "Second";
        var text = TreeCommands.CopyMopsText(new[] { source });
        var part = ws.Drawing.Machining.Parts[0];

        Assert.True(TreeCommands.PasteMops(ws, text, part));
        var pasted = part.Mops[^1];
        Assert.Equal(source.Name, pasted.Name);
        Assert.Equal(source.PrimitiveIds, pasted.PrimitiveIds);
        Assert.Equal(0.5, pasted.Properties.GetDouble(MopProp.DepthIncrement));

        Assert.True(TreeCommands.PasteFormat(ws, text, new[] { target }));
        Assert.Equal("Second", target.Name);
        Assert.Equal(new[] { b.Id }, target.PrimitiveIds);
        Assert.Equal(0.5, target.Properties.GetDouble(MopProp.DepthIncrement));
        ws.UndoLast();
        Assert.Equal(PropState.Inherit, target.Properties.Get(MopProp.DepthIncrement).State);
        Assert.False(TreeCommands.PasteMops(ws, "not json", part));
    }

    // ---------------------------------------------------------------- point generators

    private static PointListEntity LastList(Workspace ws) => ws.Drawing.AllEntities.OfType<PointListEntity>().Last();

    [Fact]
    public void Divide_CircleInSix_GivesSixEvenlySpacedPointsOnIt()
    {
        var ws = Make();
        var c = Circle(0, 20);
        ws.AddEntity(c);
        Assert.Equal(6, PointCommands.Divide(ws, new[] { c }, 6));
        var pts = LastList(ws).Points;
        Assert.All(pts, p => Assert.Equal(10, Math.Sqrt(p.X * p.X + p.Y * p.Y), 2));
        for (var i = 0; i < 6; i++) Assert.Equal(10, pts[i].DistanceTo(pts[(i + 1) % 6]), 1);
        ws.UndoLast();
        Assert.Empty(ws.Drawing.AllEntities.OfType<PointListEntity>());
    }

    [Fact]
    public void Divide_OpenLineIncludesBothEnds_StepAroundStopsWithinLength()
    {
        var ws = Make();
        var line = new LineEntity();
        line.Points.Add(new Point3(0, 0, 0));
        line.Points.Add(new Point3(10, 0, 0));
        ws.AddEntity(line);
        Assert.Equal(5, PointCommands.Divide(ws, new[] { line }, 4));
        Assert.Equal(new[] { 0.0, 2.5, 5.0, 7.5, 10.0 }, LastList(ws).Points.Select(p => p.X).ToArray());
        Assert.Equal(4, PointCommands.StepAround(ws, new[] { line }, 3));
        Assert.Equal(new[] { 0.0, 3.0, 6.0, 9.0 }, LastList(ws).Points.Select(p => p.X).ToArray());
    }

    [Fact]
    public void Fill_StaysOutOfHoles_AndOffsetFillShiftsAlternateRows()
    {
        var ws = Make();
        var outer = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 20, Height = 20 };
        var hole = new RectangleEntity { LowerLeft = new Point3(5, 5, 0), Width = 10, Height = 10 };
        ws.AddEntity(outer);
        ws.AddEntity(hole);
        PointCommands.Fill(ws, new Entity[] { outer, hole }, 2, offsetRows: false);
        var grid = LastList(ws).Points;
        Assert.NotEmpty(grid);
        Assert.DoesNotContain(grid, p => p.X > 5 && p.X < 15 && p.Y > 5 && p.Y < 15);
        Assert.Equal(new[] { 1.0, 3.0 }, grid.Where(p => p.Y == grid[0].Y).Select(p => p.X).Take(2).ToArray());

        PointCommands.Fill(ws, new Entity[] { outer }, 2, offsetRows: true);
        var rows = LastList(ws).Points.GroupBy(p => Math.Round(p.Y, 6)).OrderBy(g => g.Key).ToList();
        Assert.Equal(1.0, rows[0].Min(p => p.X), 6);
        Assert.Equal(2.0, rows[1].Min(p => p.X), 6);
        Assert.Equal(2.0, rows[1].Key - rows[0].Key, 0);
    }

    [Fact]
    public void CentersAndExtents_MakeOnePointListEach()
    {
        var ws = Make();
        var r = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 10, Height = 4 };
        ws.AddEntity(r);
        PointCommands.Centers(ws, new[] { r });
        Assert.Equal(new Point3(5, 2, 0), LastList(ws).Points.Single());
        PointCommands.Extents(ws, new[] { r });
        Assert.Equal(5, LastList(ws).Points.Count);
    }
}

public class TabCommandTests
{
    [Fact]
    public void AddRemoveClear_SwitchToManualAndUndo()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        var c = new CircleEntity { Center = new Point3(0, 0, 0), Diameter = 20 };
        ws.AddEntity(c);
        var mop = ws.AddMop(MopType.Profile, new[] { c });
        TabCommands.Add(ws, mop, new Point3(10, 0, 0));
        TabCommands.Add(ws, mop, new Point3(-10, 0, 0));
        Assert.Equal(2, mop.TabPoints.Count);
        Assert.Equal("Manual", mop.Properties.Get(MopProp.TabMethod).Value);
        Assert.False(TabCommands.Remove(ws, mop, new Point3(0, 10, 0), 1));
        Assert.True(TabCommands.Remove(ws, mop, new Point3(10.3, 0, 0), 1));
        Assert.Single(mop.TabPoints);
        ws.UndoLast();
        Assert.Equal(2, mop.TabPoints.Count);
        TabCommands.Autocalc(ws, mop);
        Assert.Empty(mop.TabPoints);
        Assert.Equal("Automatic", mop.Properties.Get(MopProp.TabMethod).Value);
        ws.UndoLast();
        ws.UndoLast();
        ws.UndoLast();
        Assert.Empty(mop.TabPoints);
        Assert.Equal(PropState.Inherit, mop.Properties.Get(MopProp.TabMethod).State);
    }
}
