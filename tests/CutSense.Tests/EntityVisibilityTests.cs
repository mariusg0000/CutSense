// WHAT: Tests of per-entity visibility (document-model.md, Entity visibility): hiding is display-only.
// HOW: Hidden entities leave view, picking, extents, export and file round trips untouched, but stay machinable.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class EntityVisibilityTests
{
    private static (Drawing D, CircleEntity Near, RectangleEntity Far) Sample()
    {
        var d = new Drawing();
        var near = (CircleEntity)d.AddEntity(new CircleEntity { Center = new Point3(5, 5, 0), Diameter = 4 });
        var far = (RectangleEntity)d.AddEntity(new RectangleEntity { LowerLeft = new Point3(100, 100, 0), Width = 10, Height = 10 });
        return (d, near, far);
    }

    [Fact]
    public void Hidden_IsNotPickedNotEnumeratedNotInExtentsNotExported()
    {
        var (d, near, far) = Sample();
        far.Visible = false;
        Assert.Equal(new[] { near }, d.VisibleEntities.ToArray());
        Assert.True(d.VisibleExtents().Max.X < 50);
        Assert.Null(Picking.Pick(d, new Point3(100, 105, 0), 0.5));
        Assert.Empty(Picking.Inside(d, new Point3(90, 90, 0), new Point3(120, 120, 0)));
        Assert.DoesNotContain("100", DxfWriter.Write(d).Split('\n').Select(s => s.Trim()));
        far.Visible = true;
        Assert.Same(far, Picking.Pick(d, new Point3(100, 105, 0), 0.5));
    }

    [Fact]
    public void Hidden_StillMachined()
    {
        var (d, _, far) = Sample();
        far.Visible = false;
        var mop = d.Machining.AddMop(MopType.Profile, new[] { far.Id });
        TestTools.Use(mop, 6.0);
        mop.Properties.SetValue(MopProp.TargetDepth, -1.0);
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        Assert.Contains(ProfileGenerator.Generate(d, ctx, TestTools.Of(ctx.Mop)).Moves, m => m.Feed == FeedKind.Cut);
    }

    [Fact]
    public void RoundTrip_KeepsHidden_MissingFieldMeansVisible()
    {
        var (d, near, far) = Sample();
        far.Visible = false;
        var back = DrawingFile.FromJson(DrawingFile.ToJson(d));
        var entities = back.Layers.SelectMany(l => l.Entities).ToList();
        Assert.True(entities[0].Visible);
        Assert.False(entities[1].Visible);
        Assert.True(near.Visible);
    }

    [Fact]
    public void ToggleEnabled_AppliesToEntitiesWithUndoRedo()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        var a = new CircleEntity { Diameter = 4 };
        var b = new CircleEntity { Diameter = 6 };
        ws.AddEntity(a);
        ws.AddEntity(b);
        b.Visible = false;
        ws.ToggleEnabled(new object[] { a, b }); // both take the opposite of the first one's state
        Assert.False(a.Visible);
        Assert.False(b.Visible);
        ws.UndoLast();
        Assert.True(a.Visible);
        Assert.False(b.Visible);
        ws.RedoLast();
        Assert.False(a.Visible);
    }

    [Fact]
    public void InspectorRow_TogglesVisibleWithUndo()
    {
        var ws = new Workspace();
        ws.New(Units.Mm);
        var c = new CircleEntity { Diameter = 4 };
        ws.AddEntity(c);
        var row = PropertyRows.For(ws, c).Single(r => r.Name == "Visible");
        row.Set("False");
        Assert.False(c.Visible);
        ws.UndoLast();
        Assert.True(c.Visible);
    }
}
