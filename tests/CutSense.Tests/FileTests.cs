// WHAT: Tests of the native file and undo/redo (T3) derived from the acceptance criteria of
// document-model.md: byte-identical saves, newer-version rejection, unknown-property
// preservation, backups, undo of a layer deletion.
// HOW: Files go to a unique temp directory per test.
using System.Text.Json.Nodes;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class FileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cutsense-test").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private static Drawing Sample()
    {
        var d = new Drawing("Sample") { Units = Units.Inch, Tag = "note\nline2" };
        d.ActiveLayer.Color = new Rgb(255, 0, 16);
        d.AddEntity(new CircleEntity { Center = new Point3(1.5, 2, 0), Diameter = 1.5, Tag = "c" });
        d.AddEntity(new ArcEntity { Center = Point3.Origin, Radius = 3, Start = 10, Sweep = 80 });
        var pl = new PolylineEntity { Transform = Matrix4.Translation(1, 2, 3) };
        pl.Shape.Closed = true;
        pl.Shape.Points.Add(new PolyPoint(0, 0));
        pl.Shape.Points.Add(new PolyPoint(10, 0, 0, 0.5));
        pl.Shape.Points.Add(new PolyPoint(10, 10));
        d.AddEntity(pl);
        d.AddEntity(new RectangleEntity { Width = 20, Height = 10, CornerRadius = 2 });
        d.AddEntity(new TextEntity { Text = "Hi", Height = 5, HorizontalAlignment = HorizontalAlign.Center });
        var region = new RegionEntity();
        region.Outer.Points.Add(new PolyPoint(0, 0));
        region.Outer.Points.Add(new PolyPoint(9, 0));
        region.Outer.Points.Add(new PolyPoint(9, 9));
        var hole = new Polyline { Closed = true };
        hole.Points.Add(new PolyPoint(2, 2));
        hole.Points.Add(new PolyPoint(3, 2));
        hole.Points.Add(new PolyPoint(3, 3));
        region.Holes.Add(hole);
        d.AddEntity(region);
        var line = d.AddEntity(new LineEntity());
        line.Points.Add(new Point3(0, 0, 0));
        line.Points.Add(new Point3(5, 5, -1));
        d.AddLayer("Two").Locked = true;
        d.AddEntity(new PointListEntity());
        return d;
    }

    [Fact]
    public void SaveLoadSave_IsByteIdentical_AndKeepsContent()
    {
        var d = Sample();
        var path = Path.Combine(_dir, "a.cts");
        DrawingFile.Save(d, path);
        var first = File.ReadAllBytes(path);
        var loaded = DrawingFile.Load(path);
        DrawingFile.Save(loaded, path);
        Assert.Equal(first, File.ReadAllBytes(path));

        Assert.Equal(Units.Inch, loaded.Units);
        Assert.Equal(2, loaded.Layers.Count);
        Assert.Equal("Two", loaded.ActiveLayer.Name);
        Assert.True(loaded.Layers[1].Locked);
        Assert.Equal(d.AllEntities.Select(e => e.Id), loaded.AllEntities.Select(e => e.Id));
        var circle = Assert.IsType<CircleEntity>(loaded.FindEntity(1));
        Assert.Equal(1.5, circle.Diameter);
        Assert.Equal("c", circle.Tag);
        var pl = Assert.IsType<PolylineEntity>(loaded.FindEntity(3));
        Assert.True(pl.Shape.Closed);
        Assert.Equal(0.5, pl.Shape.Points[1].Bulge);
        Assert.False(pl.Transform.IsIdentity);
    }

    [Fact]
    public void Ids_AreNotReusedAfterReload()
    {
        var d = new Drawing();
        var a = d.AddEntity(new CircleEntity());
        var b = d.AddEntity(new CircleEntity());
        d.RemoveEntity(b);
        var loaded = DrawingFile.FromJson(DrawingFile.ToJson(d));
        Assert.Equal(3, loaded.AddEntity(new CircleEntity()).Id);
        Assert.Equal(1, a.Id);
    }

    [Fact]
    public void LayerPartMopIds_RoundTrip_AreStable_AndNeverReused()
    {
        var d = new Drawing("Ids");
        var l2 = d.AddLayer("Second");
        var circle = d.AddEntity(new CircleEntity { Center = Point3.Origin, Diameter = 5 });
        var m1 = d.Machining.AddMop(MopType.Profile, new[] { circle.Id });
        var part1 = d.Machining.Parts[0];
        var part2 = d.Machining.AddPart();
        var m2 = d.Machining.AddMop(MopType.Pocket, new[] { circle.Id });
        Assert.Equal(new[] { 1, 2 }, d.Layers.Select(l => l.Id));
        Assert.Equal(new[] { 1, 2 }, d.Machining.Parts.Select(p => p.Id));
        Assert.Equal(new[] { 1, 2 }, new[] { m1.Id, m2.Id });

        var loaded = DrawingFile.FromJson(DrawingFile.ToJson(d));
        Assert.Equal(new[] { 1, 2 }, loaded.Layers.Select(l => l.Id));
        Assert.Equal(new[] { 1, 2 }, loaded.Machining.Parts.Select(p => p.Id));
        Assert.Equal(new[] { 1, 2 }, loaded.Machining.AllMops.Select(m => m.Id));
        Assert.Equal(DrawingFile.ToJson(d), DrawingFile.ToJson(loaded));

        loaded.Layers[1].Name = "Renamed";
        loaded.Machining.Parts[1].Name = "Renamed";
        Assert.Equal(2, loaded.Layers[1].Id);
        Assert.Equal(2, loaded.Machining.Parts[1].Id);

        loaded.Machining.Parts.RemoveAt(1);
        loaded.RemoveLayer(loaded.Layers[1]);
        var reloaded = DrawingFile.FromJson(DrawingFile.ToJson(loaded));
        Assert.Equal(3, reloaded.AddLayer("New").Id);
        Assert.Equal(3, reloaded.Machining.AddPart().Id);
        Assert.Equal(3, reloaded.Machining.AddMop(MopType.Profile, new[] { circle.Id }).Id);
    }

    [Fact]
    public void UnknownProperties_SurviveRoundTrip()
    {
        var json = JsonNode.Parse(DrawingFile.ToJson(Sample()))!.AsObject();
        json["futureThing"] = 7;
        json["layers"]![0]!["future"] = "x";
        json["layers"]![0]!["entities"]![0]!["extra"] = new JsonArray(1, 2);
        var loaded = DrawingFile.FromJson(json.ToJsonString());
        var again = JsonNode.Parse(DrawingFile.ToJson(loaded))!;
        Assert.Equal(7, (int)again["futureThing"]!);
        Assert.Equal("x", (string)again["layers"]![0]!["future"]!);
        Assert.Equal(2, again["layers"]![0]!["entities"]![0]!["extra"]!.AsArray().Count);
    }

    [Fact]
    public void NewerMajorVersion_IsRejected_NewerMinorLoads()
    {
        var json = JsonNode.Parse(DrawingFile.ToJson(new Drawing()))!.AsObject();
        json["formatVersion"] = "2.0";
        var ex = Assert.Throws<FileFormatException>(() => DrawingFile.FromJson(json.ToJsonString()));
        Assert.Contains("2.0", ex.Message);
        json["formatVersion"] = "1.7";
        DrawingFile.FromJson(json.ToJsonString());
        Assert.Throws<FileFormatException>(() => DrawingFile.FromJson("not json"));
    }

    private static Entity ReadEntity(string entityJson)
    {
        var root = JsonNode.Parse(DrawingFile.ToJson(new Drawing()))!.AsObject();
        root["layers"]![0]!["entities"] = new JsonArray(JsonNode.Parse(entityJson));
        return DrawingFile.FromJson(root.ToJsonString()).AllEntities.Single();
    }

    [Fact]
    public void Line_TwoElementPoints_ReadWithZZero()
    {
        var line = Assert.IsType<LineEntity>(ReadEntity("""{"type":"Line","points":[[0,0],[10,5]]}"""));
        Assert.Equal(new Point3(0, 0, 0), line.Points[0]);
        Assert.Equal(new Point3(10, 5, 0), line.Points[1]);
    }

    [Fact]
    public void CircleAndRectangle_TwoElementPoints_ReadWithZZero()
    {
        var circle = Assert.IsType<CircleEntity>(ReadEntity("""{"type":"Circle","center":[1,2],"diameter":4}"""));
        Assert.Equal(new Point3(1, 2, 0), circle.Center);
        var rectangle = Assert.IsType<RectangleEntity>(ReadEntity("""{"type":"Rectangle","lowerLeft":[1,2],"width":10,"height":5}"""));
        Assert.Equal(new Point3(1, 2, 0), rectangle.LowerLeft);
    }

    [Fact]
    public void Polyline_TwoThreeAndFourElementPoints_ReadWithDefaults()
    {
        var polyline = Assert.IsType<PolylineEntity>(ReadEntity("""{"type":"Polyline","closed":true,"points":[[0,0],[10,0,1],[10,5,2,0.5]]}"""));
        Assert.Equal(new PolyPoint(0, 0, 0, 0), polyline.Shape.Points[0]);
        Assert.Equal(new PolyPoint(10, 0, 1, 0), polyline.Shape.Points[1]);
        Assert.Equal(new PolyPoint(10, 5, 2, 0.5), polyline.Shape.Points[2]);
    }

    [Fact]
    public void Region_TwoAndThreeElementPoints_ReadWithZAndBulgeZero()
    {
        var region = Assert.IsType<RegionEntity>(ReadEntity("""{"type":"Region","outer":[[0,0],[10,0,1],[10,5]],"holes":[[[2,2],[3,2,7],[3,3]]]}"""));
        Assert.Equal(new PolyPoint(0, 0, 0, 0), region.Outer.Points[0]);
        Assert.Equal(new PolyPoint(10, 0, 1, 0), region.Outer.Points[1]);
        Assert.Equal(new PolyPoint(10, 5, 0, 0), region.Outer.Points[2]);
        Assert.Equal(new PolyPoint(2, 2, 0, 0), region.Holes[0].Points[0]);
        Assert.Equal(new PolyPoint(3, 2, 7, 0), region.Holes[0].Points[1]);
        Assert.Equal(new PolyPoint(3, 3, 0, 0), region.Holes[0].Points[2]);
    }

    [Fact]
    public void Line_PointWithTooFewOrTooManyElements_IsRejected()
    {
        var one = Assert.Throws<FileFormatException>(() => ReadEntity("""{"type":"Line","points":[[1],[10,5]]}"""));
        Assert.Contains("expected [x,y] or [x,y,z], got 1 element(s)", one.Message);
        var four = Assert.Throws<FileFormatException>(() => ReadEntity("""{"type":"Line","points":[[1,2,3,4],[10,5]]}"""));
        Assert.Contains("expected [x,y] or [x,y,z], got 4 element(s)", four.Message);
    }

    [Fact]
    public void Polyline_PointWithTooManyElements_IsRejected()
    {
        var ex = Assert.Throws<FileFormatException>(() => ReadEntity("""{"type":"Polyline","closed":true,"points":[[1,2,3,4,5],[10,5]]}"""));
        Assert.Contains("expected [x,y], [x,y,z] or [x,y,z,bulge], got 5 element(s)", ex.Message);
    }

    [Fact]
    public void Backups_B1HoldsPreviousAndB2TheOneBefore()
    {
        var path = Path.Combine(_dir, "b.cts");
        foreach (var name in new[] { "one", "two", "three" })
            DrawingFile.Save(new Drawing(name), path, backups: 2);
        Assert.Equal("three", DrawingFile.Load(path).Name);
        Assert.Equal("two", DrawingFile.Load(path + ".b1").Name);
        Assert.Equal("one", DrawingFile.Load(path + ".b2").Name);
        DrawingFile.Save(new Drawing("four"), path, backups: 2);
        Assert.Equal("two", DrawingFile.Load(path + ".b2").Name);
        Assert.False(File.Exists(path + ".b3"));
    }

    [Fact]
    public void Undo_DeletedLayerComesBackWithEntitiesAndIds()
    {
        var d = new Drawing();
        var layer = d.AddLayer("Two");
        d.AddEntity(new CircleEntity());
        d.AddEntity(new LineEntity());
        var undo = new UndoStack();
        undo.DeleteLayer(d, layer);
        Assert.Single(d.Layers);
        Assert.Null(d.FindEntity(1));
        undo.Undo();
        Assert.Equal(2, d.Layers.Count);
        Assert.Same(layer, d.ActiveLayer);
        Assert.Equal(new[] { 1, 2 }, layer.Entities.Select(e => e.Id));
        undo.Redo();
        Assert.Single(d.Layers);
    }

    [Fact]
    public void Undo_PropertyAndEntityCommands_AndRedoClearedByNewCommand()
    {
        var d = new Drawing();
        var undo = new UndoStack();
        var c = new CircleEntity { Diameter = 5 };
        undo.AddEntity(d, c);
        undo.Set("Diameter", () => c.Diameter, v => c.Diameter = v, 12);
        Assert.Equal(12, c.Diameter);
        undo.Undo();
        Assert.Equal(5, c.Diameter);
        undo.Redo();
        Assert.Equal(12, c.Diameter);
        undo.Undo();
        undo.Undo();
        Assert.Null(d.FindEntity(c.Id));
        undo.AddEntity(d, new LineEntity());
        Assert.False(undo.CanRedo);
    }

    [Fact]
    public void Undo_DepthIsBounded_AndClearLayerIsUndoable()
    {
        var d = new Drawing();
        d.AddEntity(new CircleEntity());
        var undo = new UndoStack(depth: 2);
        for (var i = 0; i < 5; i++) undo.AddEntity(d, new LineEntity());
        undo.Undo();
        undo.Undo();
        Assert.False(undo.CanUndo);
        Assert.Equal(4, d.ActiveLayer.EntityCount);
        undo.ClearLayer(d.ActiveLayer);
        Assert.Equal(0, d.ActiveLayer.EntityCount);
        undo.Undo();
        Assert.Equal(4, d.ActiveLayer.EntityCount);
    }
}
