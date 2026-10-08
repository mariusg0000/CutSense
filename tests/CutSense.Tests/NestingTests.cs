// WHAT: Tests of nesting, derived from the acceptance criteria of cam-nesting.md.
// HOW: Offsets are checked on a given extent; the gcode order is checked through GcodeProducer on a
// drawing with three Engrave MOPs (two share a tool, one has another).
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Post;
using Xunit;

namespace CutSense.Tests;

public class NestingTests
{
    private static readonly Box3 Ten = new(new Point3(0, 0, 0), new Point3(10, 10, 0));

    private static List<Point3> Offsets(Nesting n) => NestPlacement.Offsets(n, new Drawing(), Ten);

    [Fact]
    public void GridKeepsTheSpacingBetweenOutermostToolpaths()
    {
        var o = Offsets(new Nesting { Method = NestMethod.Grid, Rows = 2, Columns = 3, Spacing = 5 });
        Assert.Equal(6, o.Count);
        Assert.Equal(new Point3(15, 0, 0), o[1]);
        Assert.Equal(new Point3(0, 15, 0), o[3]);
    }

    [Fact]
    public void IsoGridShiftsEverySecondRowByHalfAPitch()
    {
        var o = Offsets(new Nesting { Method = NestMethod.IsoGrid, Rows = 2, Columns = 2, Spacing = 0 });
        Assert.Equal(0, o[0].X);
        Assert.Equal(5, o[2].X);
        Assert.Equal(10, o[2].Y);
    }

    [Fact]
    public void GridOrderAndAlternateChangeTheSequence()
    {
        var left = Offsets(new Nesting { Method = NestMethod.Grid, Columns = 2, Order = GridOrder.LeftDown });
        Assert.Equal(-10, left[1].X);
        var snake = Offsets(new Nesting { Method = NestMethod.Grid, Rows = 2, Columns = 2, Alternate = true });
        Assert.Equal(new Point3(10, 10, 0), snake[2]);
        var columnsFirst = Offsets(new Nesting { Method = NestMethod.Grid, Rows = 2, Columns = 2, Order = GridOrder.UpRight });
        Assert.Equal(new Point3(0, 10, 0), columnsFirst[1]);
    }

    [Fact]
    public void ManualAndPointListUseTheirOwnOffsets()
    {
        var d = new Drawing();
        var list = new PointListEntity();
        list.Points.AddRange(new[] { new Point3(1, 2, 0), new Point3(3, 4, 0) });
        d.AddEntity(list);
        Assert.Equal(list.Points, NestPlacement.Offsets(new Nesting { Method = NestMethod.PointList, PointListId = list.Id }, d, Ten));
        var manual = new Nesting { Method = NestMethod.Manual };
        manual.Items.Add(new Point3(7, 8, 0));
        Assert.Equal(new[] { new Point3(7, 8, 0) }, Offsets(manual));
    }

    private static Drawing Engraving(NestGcodeOrder order, int copies)
    {
        var d = new Drawing("n") { Units = Units.Mm };
        var line = new PolylineEntity();
        line.Shape.Points.Add(new PolyPoint(0, 0));
        line.Shape.Points.Add(new PolyPoint(10, 0));
        d.AddEntity(line);
        foreach (var tool in new[] { 1, 1, 2 })
        {
            var m = d.Machining.AddMop(MopType.Engrave, new[] { line.Id });
            m.Properties.SetValue(MopProp.ToolNumber, (double)tool);
        }
        var nest = d.Machining.ActivePart!.Nesting;
        nest.Method = NestMethod.Grid;
        nest.Columns = copies;
        nest.GcodeOrder = order;
        return d;
    }

    private static int ToolChanges(NestGcodeOrder order)
    {
        var libs = new GcodeLibraries(new[] { new PresetLibrary("Standard-mm") }, new[] { TestTools.Standard() }, DefaultPosts.Shipped());
        var text = GcodeProducer.Produce(Engraving(order, 2), libs, new DateTime(2026, 1, 1)).Text;
        return text.Split('\n').Count(l => l.Contains("M6"));
    }

    [Fact]
    public void AutoOrderChangesToolOncePerGroup()
    {
        Assert.Equal(2, ToolChanges(NestGcodeOrder.Auto));
        Assert.Equal(4, ToolChanges(NestGcodeOrder.AllMopsPerCopy));
    }

    [Fact]
    public void NestingSurvivesSaveAndLoad()
    {
        var d = Engraving(NestGcodeOrder.NestEachMop, 3);
        d.Machining.ActivePart!.Nesting.Items.Add(new Point3(1, 2, 0));
        var back = DrawingFile.FromJson(DrawingFile.ToJson(d)).Machining;
        var n = back.Parts[0].Nesting;
        Assert.Equal((NestMethod.Grid, 3, NestGcodeOrder.NestEachMop), (n.Method, n.Columns, n.GcodeOrder));
        Assert.Single(n.Items);
    }
}
