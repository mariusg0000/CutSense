// WHAT: Tests of MOP sources by group (cam-operations-common.md, Source objects): resolution, AddMop, warnings, persistence.
// HOW: A MOP stores group ids; members are resolved at generation, hidden members included.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;
using Xunit;

namespace CutSense.Tests;

public class GroupMopTests
{
    private static RectangleEntity Rect(double x) => new() { LowerLeft = new Point3(x, 0, 0), Width = 10, Height = 10 };

    private static (Workspace Ws, RectangleEntity A, RectangleEntity B, EntityGroup G) Sample()
    {
        var ws = new Workspace();
        var a = Rect(0);
        var b = Rect(20);
        ws.AddEntity(a);
        ws.AddEntity(b);
        var g = GroupCommands.Group(ws, new Entity[] { a, b })!;
        return (ws, a, b, g);
    }

    private static int Shapes(Drawing d, Mop mop, List<string> warnings) => SourceShapes.Collect(d, mop, warnings, 0.01).Count;

    [Fact]
    public void AddMop_WholeGroupGoesToGroupIds_FollowsMembership()
    {
        var (ws, a, b, g) = Sample();
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a, b });
        Assert.Equal(new[] { g.Id }, mop.GroupIds);
        Assert.Empty(mop.PrimitiveIds);
        Assert.Equal(2, Shapes(ws.Drawing, mop, new()));
        var c = Rect(40);
        ws.AddEntity(c);
        c.GroupId = g.Id;
        Assert.Equal(3, Shapes(ws.Drawing, mop, new()));
    }

    [Fact]
    public void AddMop_PartialGroupAndUngroupedGoByEntity()
    {
        var (ws, a, _, _) = Sample();
        var c = Rect(40);
        ws.AddEntity(c);
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a, c });
        Assert.Empty(mop.GroupIds);
        Assert.Equal(new[] { a.Id, c.Id }, mop.PrimitiveIds);
    }

    [Fact]
    public void HiddenMembers_AreStillMachined()
    {
        var (ws, a, b, _) = Sample();
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a, b });
        b.Visible = false;
        Assert.Equal(2, Shapes(ws.Drawing, mop, new()));
    }

    [Fact]
    public void SourceIds_AreDistinct()
    {
        var (ws, a, b, _) = Sample();
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a, b });
        mop.PrimitiveIds.Add(a.Id);
        Assert.Equal(new[] { a.Id, b.Id }, mop.SourceIds(ws.Drawing));
    }

    [Fact]
    public void DeletedGroup_GivesWarning()
    {
        var (ws, a, b, g) = Sample();
        var mop = ws.AddMop(MopType.Profile, new Entity[] { a, b });
        GroupCommands.Ungroup(ws, new Entity[] { a });
        var warnings = new List<string>();
        Assert.Equal(0, Shapes(ws.Drawing, mop, warnings));
        Assert.Contains($"Source group {g.Id} no longer exists.", warnings);
    }

    [Fact]
    public void RoundTrip_KeepsGroupIds()
    {
        var (ws, a, b, g) = Sample();
        ws.AddMop(MopType.Profile, new Entity[] { a, b });
        var back = DrawingFile.FromJson(DrawingFile.ToJson(ws.Drawing));
        Assert.Equal(new[] { g.Id }, back.Machining.AllMops.Single().GroupIds);
    }
}
