// WHAT: Tests of the document model (T2) derived from the acceptance criteria of
// document-model.md and cad-entities.md.
// HOW: Pure model tests, no file or UI access.
using CamAll.Core.Geometry;
using CamAll.Core.Model;
using Xunit;

namespace CamAll.Tests;

public class ModelTests
{
    [Fact]
    public void NewDrawing_HasDefaultLayerActiveAndEmpty()
    {
        var d = new Drawing();
        Assert.Single(d.Layers);
        Assert.Equal("Default", d.Layers[0].Name);
        Assert.Same(d.Layers[0], d.ActiveLayer);
        Assert.Equal(0, d.Layers[0].EntityCount);
        Assert.Equal(Units.Mm, d.Units);
    }

    [Fact]
    public void EntityIds_AreUniquePositiveAndNeverReused()
    {
        var d = new Drawing();
        var a = d.AddEntity(new CircleEntity { Diameter = 5 });
        var b = d.AddEntity(new LineEntity());
        Assert.Equal(1, a.Id);
        Assert.Equal(2, b.Id);
        d.RemoveEntity(b);
        var c = d.AddEntity(new PointListEntity());
        Assert.Equal(3, c.Id);
        Assert.Equal("Circle (1)", a.Label);
    }

    [Fact]
    public void ReAddedEntity_KeepsItsId_AndDuplicateIdIsRejected()
    {
        var d = new Drawing();
        var a = d.AddEntity(new CircleEntity());
        d.RemoveEntity(a);
        d.AddEntity(a);
        Assert.Equal(1, a.Id);
        Assert.Throws<InvalidOperationException>(() => d.AddEntity(a));
    }

    [Fact]
    public void UnitChange_LeavesCoordinatesUnchanged()
    {
        var d = new Drawing();
        var line = d.AddEntity(new LineEntity());
        line.Points.Add(new Point3(10, 20, 0));
        d.Units = Units.Inch;
        Assert.Equal(new Point3(10, 20, 0), line.Points[0]);
    }

    [Fact]
    public void Layers_ActiveLayerAndLastLayerRules()
    {
        var d = new Drawing();
        var second = d.AddLayer("Two");
        Assert.Same(second, d.ActiveLayer);
        var e = d.AddEntity(new CircleEntity());
        Assert.Contains(e, second.Entities);
        d.RemoveLayer(second);
        Assert.Same(d.Layers[0], d.ActiveLayer);
        Assert.Throws<InvalidOperationException>(() => d.RemoveLayer(d.Layers[0]));
    }

    [Fact]
    public void MoveEntity_ChangesLayerAndKeepsId()
    {
        var d = new Drawing();
        var e = d.AddEntity(new CircleEntity());
        var other = d.AddLayer("Other");
        d.MoveEntity(e, other);
        Assert.Empty(d.Layers[0].Entities);
        Assert.Contains(e, other.Entities);
        Assert.Equal(1, e.Id);
    }

    [Fact]
    public void Circle_DiameterEditChangesRadius_AndExtents()
    {
        var c = new CircleEntity { Center = new Point3(5, 5, 0), Diameter = 20 };
        Assert.Equal(10, c.Radius);
        var box = c.Extents();
        Assert.Equal(-5, box.Min.X, 0.01);
        Assert.Equal(15, box.Max.Y, 0.01);
        c.Diameter = 10;
        Assert.Equal(5, c.Radius);
    }

    [Fact]
    public void Arc_StartAndSweepGiveEndpoints()
    {
        var a = new ArcEntity { Center = Point3.Origin, Radius = 10, Start = 0, Sweep = 90 };
        Assert.Equal(10, a.Geometry.StartPoint.X, 9);
        Assert.Equal(10, a.Geometry.EndPoint.Y, 9);
    }

    [Fact]
    public void Rectangle_PlainAndRoundedConversion()
    {
        var r = new RectangleEntity { LowerLeft = new Point3(0, 0, 0), Width = 20, Height = 10 };
        var plain = r.ToPolyline();
        Assert.True(plain.Closed);
        Assert.Equal(4, plain.Points.Count);
        Assert.Equal(60, plain.Length, 9);

        r.CornerRadius = 2;
        var rounded = r.ToPolyline();
        Assert.Equal(8, rounded.Points.Count);
        Assert.Equal(60 - 16 + 2 * Math.PI * 2, rounded.Length, 9);
        var box = r.Extents();
        Assert.Equal(0, box.Min.X, 6);
        Assert.Equal(20, box.Max.X, 6);
    }

    [Fact]
    public void Transform_MovesExtents_AndRotatedCurvesReportTrueExtent()
    {
        var c = new CircleEntity { Center = Point3.Origin, Diameter = 20, Transform = Matrix4.Translation(100, 0, 0) };
        var box = c.Extents();
        Assert.Equal(90, box.Min.X, 0.01);
        Assert.Equal(110, box.Max.X, 0.01);

        var line = new LineEntity { Transform = Matrix4.RotationZ(90) };
        line.Points.Add(new Point3(0, 0, 0));
        line.Points.Add(new Point3(10, 0, 0));
        var lb = line.Extents();
        Assert.Equal(10, lb.Max.Y, 9);
        Assert.Equal(0, lb.Max.X, 9);
    }

    [Fact]
    public void VisibleExtents_IgnoreHiddenLayers()
    {
        var d = new Drawing();
        d.AddEntity(new CircleEntity { Center = Point3.Origin, Diameter = 10 });
        var hidden = d.AddLayer("Hidden");
        d.AddEntity(new CircleEntity { Center = new Point3(500, 0, 0), Diameter = 10 }, hidden);
        hidden.Visible = false;
        Assert.Equal(5, d.VisibleExtents().Max.X, 0.01);
    }

    [Fact]
    public void Prop_EffectiveValueFollowsState()
    {
        Assert.Equal(3.0, Prop<double>.OfValue(3.0).Effective);
        Assert.Equal(7.0, Prop<double>.OfDefault(7.0).Effective);
        Assert.Equal(PropState.Auto, Prop<double>.OfAuto(1.5).State);
        Assert.Equal(1.5, Prop<double>.OfAuto(1.5).Effective);
    }

    [Fact]
    public void Text_DefaultsFollowSpec()
    {
        var t = new TextEntity();
        Assert.Equal(1, t.CharSpace);
        Assert.Equal(1, t.LineSpace);
        Assert.True(t.Regular);
        Assert.Equal(HorizontalAlign.Left, t.HorizontalAlignment);
    }
}
