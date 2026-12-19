// WHAT: Tests of the screenshot annotation layout (coordinate ticks, origin, scale bar and
// entity labels) derived from the hand-computed cases of the task contract.
// HOW: Pure ViewCamera geometry on a top orthographic camera; expected screen positions are
// value * Scale from the visible rectangle origin, with no UI involved.
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class ViewAnnotationTests
{
    private static ViewCamera TopCamera(double scale, double targetX, double targetY) =>
        new() { Width = 1000, Height = 500, Scale = scale, Target = new Point3(targetX, targetY, 0) };

    private static ViewAnnotation Layout(ViewCamera camera, Units units = Units.Mm, IEnumerable<Entity>? visible = null, IReadOnlyCollection<Entity>? requested = null, bool labels = true) =>
        ViewAnnotation.Layout(camera, 10, units, visible ?? Array.Empty<Entity>(), requested ?? Array.Empty<Entity>(), labels);

    private static LineEntity Line(Drawing d, double x0, double y0, double x1, double y1)
    {
        var e = d.AddEntity(new LineEntity());
        e.Points.Add(new Point3(x0, y0, 0));
        e.Points.Add(new Point3(x1, y1, 0));
        return e;
    }

    [Fact]
    public void TopOrtho_TicksOriginAndScaleBar()
    {
        var a = Layout(TopCamera(10, 50, 25));
        Assert.Equal(Enumerable.Range(0, 11).Select(i => (double)(i * 10)), a.XTicks.Select(t => t.Value));
        foreach (var t in a.XTicks) Assert.Equal(t.Value * 10, t.Position, 6);
        Assert.Equal(Enumerable.Range(0, 6).Select(i => (double)(i * 10)), a.YTicks.Select(t => t.Value));
        foreach (var t in a.YTicks) Assert.Equal(500 - t.Value * 10, t.Position, 6);
        Assert.Equal((0, 500), a.Origin!.Value);
        Assert.Equal(200, a.ScaleBar!.Value.PixelLength, 6);
        Assert.Equal(20, a.ScaleBar.Value.Value, 6);
        Assert.Equal("20 mm", a.ScaleBar.Value.Label);
        Assert.Equal(0, a.LabeledCount);
        Assert.False(a.LabelsOmitted);
    }

    [Fact]
    public void TopOrtho_LowScale_StepGrows()
    {
        var a = Layout(TopCamera(1, 500, 250));
        Assert.Equal(Enumerable.Range(0, 11).Select(i => (double)(i * 100)), a.XTicks.Select(t => t.Value));
    }

    [Fact]
    public void TopOrtho_HighScale_StepShrinks()
    {
        var a = Layout(TopCamera(100, 5, 2.5));
        Assert.Equal(Enumerable.Range(0, 11).Select(i => (double)i), a.XTicks.Select(t => t.Value));
    }

    [Fact]
    public void InchUnits_ScaleBarLabelEndsWithIn()
    {
        var a = Layout(TopCamera(10, 50, 25), Units.Inch);
        Assert.EndsWith(" in", a.ScaleBar!.Value.Label);
    }

    [Fact]
    public void Perspective_NoTicksOriginOrScaleBar_LabelsStillComputed()
    {
        var camera = TopCamera(10, 50, 25);
        camera.Perspective = true;
        var d = new Drawing();
        var inside = Line(d, 40, 20, 60, 30);
        Line(d, 1000, 1000, 1010, 1010);
        var a = Layout(camera, visible: d.VisibleEntities);
        Assert.Empty(a.XTicks);
        Assert.Empty(a.YTicks);
        Assert.Null(a.Origin);
        Assert.Null(a.ScaleBar);
        var expected = camera.Project(new Point3(50, 25, 0));
        var label = Assert.Single(a.Labels);
        Assert.Equal(inside.Id, label.EntityId);
        Assert.Equal(expected.X, label.X, 6);
        Assert.Equal(expected.Y, label.Y, 6);
        Assert.False(a.LabelsOmitted);
    }

    [Fact]
    public void Labels_InFrameEntitiesAtProjectedCentres()
    {
        var d = new Drawing();
        var e1 = Line(d, 0, 0, 10, 10);
        var e2 = Line(d, 20, 20, 30, 30);
        var e3 = Line(d, 40, 0, 50, 10);
        Line(d, 200, 200, 210, 210);
        var a = Layout(TopCamera(10, 50, 25), visible: d.VisibleEntities);
        Assert.Equal(3, a.LabeledCount);
        Assert.False(a.LabelsOmitted);
        Assert.Equal(new[] { e1.Id, e2.Id, e3.Id }, a.Labels.Select(l => l.EntityId));
        Assert.Equal((50, 450), (a.Labels[0].X, a.Labels[0].Y));
        Assert.Equal((250, 250), (a.Labels[1].X, a.Labels[1].Y));
        Assert.Equal((450, 450), (a.Labels[2].X, a.Labels[2].Y));
    }

    [Fact]
    public void LabelsFalse_NoLabelsButTicksOriginScaleBarUnchanged()
    {
        var d = new Drawing();
        Line(d, 0, 0, 10, 10);
        var camera = TopCamera(10, 50, 25);
        var withLabels = Layout(camera, visible: d.VisibleEntities, labels: true);
        Assert.NotEmpty(withLabels.Labels);
        var without = Layout(camera, visible: d.VisibleEntities, labels: false);
        Assert.Empty(without.Labels);
        Assert.False(without.LabelsOmitted);
        Assert.Equal(withLabels.XTicks, without.XTicks);
        Assert.Equal(withLabels.YTicks, without.YTicks);
        Assert.Equal(withLabels.Origin, without.Origin);
        Assert.Equal(withLabels.ScaleBar, without.ScaleBar);
    }

    [Fact]
    public void Labels_Over100_OnlyRequested()
    {
        var d = new Drawing();
        var entities = Enumerable.Range(0, 101).Select(i => Line(d, i * 0.5, 0, i * 0.5 + 0.4, 1)).ToList();
        var camera = TopCamera(10, 50, 25);

        var withRequested = Layout(camera, visible: d.VisibleEntities, requested: new[] { entities[42] });
        var label = Assert.Single(withRequested.Labels);
        Assert.Equal(entities[42].Id, label.EntityId);
        Assert.Equal(1, withRequested.LabeledCount);
        Assert.True(withRequested.LabelsOmitted);

        var noneRequested = Layout(camera, visible: d.VisibleEntities);
        Assert.Empty(noneRequested.Labels);
        Assert.Equal(0, noneRequested.LabeledCount);
        Assert.True(noneRequested.LabelsOmitted);
    }
}
