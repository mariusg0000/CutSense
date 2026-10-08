// WHAT: The edit commands of cad-editing.md as operations on a Workspace: transforms (move, rotate,
// resize, align, centre, mirror, arrays, apply transformations), shape operations (explode, join,
// offset, booleans, trim, fillet, intersections, convert, polyline edits) and measuring.
// HOW: Each command builds one ChangeSet and applies it as a single undo step. Commands that modify
// shapes replace the entity and keep its ID (MOPs follow); commands that derive shapes remove or keep
// the sources as the spec says and add new entities to the active layer. Geometry comes from
// Shapes2D, Intersections and EntityConvert; tolerances come from Workspace.Tolerance.
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public enum AlignPoint { None, Min, Center, Max }

public static class EditCommands
{
    // ------------------------------------------------------------------ transforms

    /// <summary>Applies `m` after each entity's own transform; baked into the geometry when AutoApplyTransformations is on.</summary>
    public static void Transform(Workspace ws, IReadOnlyList<Entity> entities, Matrix4 m, string name)
    {
        var cs = new ChangeSet();
        foreach (var e in entities) cs.Replace(e, Moved(ws, e, m));
        ws.Apply(name, cs);
    }

    private static Entity Moved(Workspace ws, Entity e, Matrix4 m)
    {
        if (ws.AutoApplyTransformations) return EntityTransform.Bake(e, m, ws.Tolerance);
        var copy = EntityTransform.Copy(e);
        copy.Transform = m * e.Transform;
        return copy;
    }

    public static void Move(Workspace ws, IReadOnlyList<Entity> entities, double dx, double dy, double dz = 0) =>
        Transform(ws, entities, Matrix4.Translation(dx, dy, dz), "Move");

    /// <summary>Moves point `from[0]` to `to[0]`; with two points the selection also turns so that point 2 lies on the line from to[0] to to[1].</summary>
    public static void MoveByPoints(Workspace ws, IReadOnlyList<Entity> entities, IReadOnlyList<Point3> from, IReadOnlyList<Point3> to)
    {
        if (from.Count == 0 || to.Count == 0) return;
        var m = Matrix4.Translation(to[0].X - from[0].X, to[0].Y - from[0].Y, to[0].Z - from[0].Z);
        if (from.Count > 1 && to.Count > 1)
        {
            var was = Math.Atan2(from[1].Y - from[0].Y, from[1].X - from[0].X);
            var now = Math.Atan2(to[1].Y - to[0].Y, to[1].X - to[0].X);
            m = RotationAbout(to[0], (now - was) * 180.0 / Math.PI, 'Z') * Matrix4.Translation(to[0].X - from[0].X, to[0].Y - from[0].Y, to[0].Z - from[0].Z);
        }
        Transform(ws, entities, m, "Move");
    }

    public static Matrix4 RotationAbout(Point3 c, double degrees, char axis)
    {
        var r = axis switch { 'X' => Matrix4.RotationX(degrees), 'Y' => Matrix4.RotationY(degrees), _ => Matrix4.RotationZ(degrees) };
        return Matrix4.Translation(c.X, c.Y, c.Z) * r * Matrix4.Translation(-c.X, -c.Y, -c.Z);
    }

    public static void Rotate(Workspace ws, IReadOnlyList<Entity> entities, Point3 center, double degrees, char axis = 'Z') =>
        Transform(ws, entities, RotationAbout(center, degrees, axis), "Rotate");

    public static Box3 ExtentsOf(Workspace ws, IEnumerable<Entity> entities) =>
        entities.Aggregate(Box3.Empty, (box, e) => box.Union(e.Extents(ws.Tolerance)));

    /// <summary>Scales per axis about the lower corner of the selection's extents (a factor of 1 leaves that axis unchanged).</summary>
    public static void Resize(Workspace ws, IReadOnlyList<Entity> entities, double sx, double sy, double sz)
    {
        var box = ExtentsOf(ws, entities);
        if (box.IsEmpty) return;
        var o = box.Min;
        var m = Matrix4.Translation(o.X, o.Y, o.Z) * Matrix4.Scale(sx, sy, sz) * Matrix4.Translation(-o.X, -o.Y, -o.Z);
        Transform(ws, entities, m, "Resize");
    }

    /// <summary>Moves the selection so the chosen extents point of each axis lands on its target; None leaves the axis alone.</summary>
    public static void Align(Workspace ws, IReadOnlyList<Entity> entities, (AlignPoint Point, double Target) x, (AlignPoint Point, double Target) y, (AlignPoint Point, double Target) z)
    {
        var box = ExtentsOf(ws, entities);
        if (box.IsEmpty) return;
        static double Delta(AlignPoint p, double min, double max, double target) => p switch
        {
            AlignPoint.Min => target - min,
            AlignPoint.Center => target - (min + max) / 2,
            AlignPoint.Max => target - max,
            _ => 0,
        };
        Transform(ws, entities, Matrix4.Translation(
            Delta(x.Point, box.Min.X, box.Max.X, x.Target),
            Delta(y.Point, box.Min.Y, box.Max.Y, y.Target),
            Delta(z.Point, box.Min.Z, box.Max.Z, z.Target)), "Align");
    }

    /// <summary>Centres the selection on the origin by its extents or by the average of its control points (XY).</summary>
    public static void Center(Workspace ws, IReadOnlyList<Entity> entities, bool ofPoints)
    {
        Point3 c;
        if (ofPoints)
        {
            var points = entities.SelectMany(e => EntityConvert.ToPolylines(e, ws.Tolerance)).SelectMany(p => p.Points).ToList();
            if (points.Count == 0) return;
            c = new Point3(points.Average(p => p.X), points.Average(p => p.Y), 0);
        }
        else
        {
            var box = ExtentsOf(ws, entities);
            if (box.IsEmpty) return;
            c = new Point3((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2, 0);
        }
        Transform(ws, entities, Matrix4.Translation(-c.X, -c.Y, 0), "Center");
    }

    /// <summary>Bakes each entity's Transform into its geometry and resets the matrix.</summary>
    public static void ApplyTransformations(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var cs = new ChangeSet();
        foreach (var e in entities.Where(e => !e.Transform.IsIdentity))
        {
            var baked = EntityTransform.Bake(e, Matrix4.Identity, ws.Tolerance);
            baked.Transform = e is TextEntity ? Matrix4.Identity : baked.Transform;
            cs.Replace(e, baked);
        }
        ws.Apply("Apply transformations", cs);
    }

    // ------------------------------------------------------------------ copies

    private static List<Entity> Copies(Workspace ws, IEnumerable<Entity> entities, Matrix4 m) =>
        entities.Select(e => Moved(ws, e, m)).ToList();

    /// <summary>Adds a mirrored copy about the line through `a` and `b`.</summary>
    public static void Mirror(Workspace ws, IReadOnlyList<Entity> entities, Point3 a, Point3 b)
    {
        var angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 2;
        var (c, s) = (Math.Cos(angle), Math.Sin(angle));
        var reflect = new Matrix4(new[] { c, s, 0, 0, s, -c, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 });
        var m = Matrix4.Translation(a.X, a.Y, a.Z) * reflect * Matrix4.Translation(-a.X, -a.Y, -a.Z);
        AddAll(ws, "Mirror", Copies(ws, entities, m));
    }

    /// <summary>`count` copies; copy n is offset by n times `offset` and scaled by 1+(scale-1)n about the selection centre.</summary>
    public static void ArrayCopy(Workspace ws, IReadOnlyList<Entity> entities, int count, Point3 offset, double scale = 1)
    {
        var box = ExtentsOf(ws, entities);
        if (box.IsEmpty) return;
        var c = box.Center;
        var copies = new List<Entity>();
        for (var n = 1; n <= count; n++)
        {
            var f = 1 + (scale - 1) * n;
            var m = Matrix4.Translation(offset.X * n, offset.Y * n, offset.Z * n)
                    * Matrix4.Translation(c.X, c.Y, c.Z) * Matrix4.Scale(f, f, f) * Matrix4.Translation(-c.X, -c.Y, -c.Z);
            copies.AddRange(Copies(ws, entities, m));
        }
        AddAll(ws, "Array copy", copies);
    }

    /// <summary>`count` copies, each turned a further `angles` degrees (about X, Y and Z, applied in that order) about `center`.</summary>
    public static void PolarArray(Workspace ws, IReadOnlyList<Entity> entities, Point3 center, int count, Point3 angles)
    {
        var copies = new List<Entity>();
        for (var n = 1; n <= count; n++)
        {
            var turn = Matrix4.RotationZ(angles.Z * n) * Matrix4.RotationY(angles.Y * n) * Matrix4.RotationX(angles.X * n);
            var m = Matrix4.Translation(center.X, center.Y, center.Z) * turn * Matrix4.Translation(-center.X, -center.Y, -center.Z);
            copies.AddRange(Copies(ws, entities, m));
        }
        AddAll(ws, "Polar array copy", copies);
    }

    private static void AddAll(Workspace ws, string name, List<Entity> added)
    {
        var cs = new ChangeSet();
        foreach (var e in added) cs.Add(e);
        ws.Apply(name, cs);
    }

    // ------------------------------------------------------------------ shape operations

    private static PolylineEntity AsEntity(Polyline p)
    {
        var e = new PolylineEntity();
        e.Shape.Closed = p.Closed;
        e.Shape.Points.AddRange(p.Points);
        return e;
    }

    private static List<Polyline> Shapes(Workspace ws, IEnumerable<Entity> entities) =>
        entities.SelectMany(e => EntityConvert.ToPolylines(e, ws.Tolerance)).ToList();

    /// <summary>Replaces each entity by its parts (new IDs).</summary>
    public static void Explode(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var cs = new ChangeSet();
        foreach (var e in entities)
        {
            var parts = EntityConvert.Explode(e);
            if (parts.Count == 0) continue;
            cs.Remove(e);
            parts.ForEach(cs.Add);
        }
        cs.Select = cs.Added.ToList();
        ws.Apply("Explode", cs);
    }

    /// <summary>Chains lines, arcs and open polylines whose ends are within `tolerance` into polylines.</summary>
    public static void Join(Workspace ws, IReadOnlyList<Entity> entities, double tolerance)
    {
        var used = entities.Where(e => e is LineEntity or ArcEntity or PolylineEntity).ToList();
        var joined = Shapes2D.Join(Shapes(ws, used), tolerance);
        var cs = new ChangeSet();
        used.ForEach(cs.Remove);
        joined.ForEach(p => cs.Add(AsEntity(p)));
        cs.Select = cs.Added.ToList();
        ws.Apply("Join", cs);
    }

    /// <summary>New outlines at `distance` (positive outside) from each selected shape; open shapes get a one-sided offset.</summary>
    public static void Offset(Workspace ws, IReadOnlyList<Entity> entities, double distance)
    {
        var cs = new ChangeSet();
        foreach (var e in entities)
        {
            var shapes = EntityConvert.ToPolylines(e, ws.Tolerance);
            var closed = shapes.Where(s => s.Closed).ToList();
            if (closed.Count > 0) Shapes2D.Offset(closed, distance, ws.Tolerance).ForEach(p => cs.Add(AsEntity(p)));
            foreach (var open in shapes.Where(s => !s.Closed))
                Shapes2D.SideOffset(open, distance, ws.Tolerance).ForEach(p => cs.Add(AsEntity(p)));
        }
        cs.Select = cs.Added.ToList();
        ws.Apply("Offset", cs);
    }

    /// <summary>Closed outlines enclosing each open shape at `distance`.</summary>
    public static void OpenOffset(Workspace ws, IReadOnlyList<Entity> entities, double distance)
    {
        var cs = new ChangeSet();
        foreach (var open in entities.SelectMany(e => EntityConvert.ToPolylines(e, ws.Tolerance)).Where(s => !s.Closed))
            Shapes2D.OpenOffset(open, Math.Abs(distance), ws.Tolerance).ForEach(p => cs.Add(AsEntity(p)));
        cs.Select = cs.Added.ToList();
        ws.Apply("Open offset", cs);
    }

    /// <summary>Union of all closed selected shapes, replacing them.</summary>
    public static void Union(Workspace ws, IReadOnlyList<Entity> entities) =>
        Boolean(ws, "Union", entities, entities, (a, _) => Shapes2D.Union(a, ws.Tolerance), all: true);

    /// <summary>Removes the shapes of the other selected entities from the first selected entity.</summary>
    public static void Subtract(Workspace ws, IReadOnlyList<Entity> entities) =>
        Boolean(ws, "Subtract", entities.Take(1).ToList(), entities.Skip(1).ToList(), (a, b) => Shapes2D.Difference(a, b, ws.Tolerance));

    /// <summary>Intersection of the first two selected entities.</summary>
    public static void Intersect(Workspace ws, IReadOnlyList<Entity> entities) =>
        Boolean(ws, "Intersection", entities.Take(1).ToList(), entities.Skip(1).Take(1).ToList(), (a, b) => Shapes2D.Intersection(a, b, ws.Tolerance));

    private static void Boolean(Workspace ws, string name, IReadOnlyList<Entity> subjects, IReadOnlyList<Entity> clips,
        Func<List<Polyline>, List<Polyline>, List<Polyline>> operation, bool all = false)
    {
        if (!all && (subjects.Count == 0 || clips.Count == 0)) return;
        var a = Shapes(ws, subjects).Where(s => s.Closed).ToList();
        var b = Shapes(ws, clips).Where(s => s.Closed).ToList();
        var result = operation(a, b);
        var cs = new ChangeSet();
        foreach (var e in subjects.Concat(clips).Distinct()) cs.Remove(e);
        result.ForEach(p => cs.Add(AsEntity(p)));
        cs.Select = cs.Added.ToList();
        ws.Apply(name, cs);
    }

    /// <summary>
    /// Cuts the target shapes at the cutter shapes and deletes the pieces inside (or outside) the
    /// cutters. The cutters stay; trimmed targets are replaced by new polylines.
    /// </summary>
    public static void Trim(Workspace ws, IReadOnlyList<Entity> targets, IReadOnlyList<Entity> cutters, bool deleteInside)
    {
        var cutShapes = Shapes(ws, cutters).Where(s => s.Closed).ToList();
        if (cutShapes.Count == 0) return;
        var tester = new Shapes2D.PointTester(cutShapes, ws.Tolerance);
        var cs = new ChangeSet();
        foreach (var e in targets)
        {
            cs.Remove(e);
            foreach (var shape in EntityConvert.ToPolylines(e, ws.Tolerance))
                foreach (var piece in SplitAtPoints(shape, cutShapes.SelectMany(c => Intersections.Between(shape, c, ws.Tolerance)), ws.Tolerance))
                {
                    var mid = piece.SplitAt(piece.Length / 2).Head.Points[^1];
                    if (tester.Contains(mid.X, mid.Y) != deleteInside) cs.Add(AsEntity(piece));
                }
        }
        cs.Select = cs.Added.ToList();
        ws.Apply("Trim", cs);
    }

    /// <summary>
    /// Trim by click: cuts `target` at its crossings with the cutters and deletes the piece nearest to
    /// `click`; the remaining pieces replace it. Returns false when nothing crosses the target.
    /// </summary>
    public static bool TrimAt(Workspace ws, Entity target, IEnumerable<Entity> cutters, Point3 click)
    {
        var cutShapes = Shapes(ws, cutters.Where(c => c != target));
        var shapes = EntityConvert.ToPolylines(target, ws.Tolerance);
        if (shapes.Count == 0 || cutShapes.Count == 0) return false;
        var hit = shapes.OrderBy(s => s.Project(click, ws.Tolerance).Distance).First();
        var pieces = SplitAtPoints(hit, cutShapes.SelectMany(c => Intersections.Between(hit, c, ws.Tolerance)), ws.Tolerance);
        if (pieces.Count < 2) return false;
        pieces.Remove(pieces.OrderBy(p => p.Project(click, ws.Tolerance).Distance).First());
        var cs = new ChangeSet();
        cs.Remove(target);
        foreach (var p in shapes.Where(s => s != hit).Concat(pieces)) cs.Add(AsEntity(p));
        cs.Select = cs.Added.ToList();
        ws.Apply("Trim", cs);
        return true;
    }

    /// <summary>Rounds the corners between straight segments with arcs of `radius`; returns false when nothing changed.</summary>
    public static bool Fillet(Workspace ws, IReadOnlyList<Entity> entities, double radius)
    {
        var cs = new ChangeSet();
        foreach (var e in entities.Where(e => e is PolylineEntity or RectangleEntity))
        {
            var shape = EntityConvert.ToPolylines(e, ws.Tolerance)[0];
            var rounded = Fillet(shape, radius);
            if (rounded is not null) cs.Replace(e, AsEntity(rounded));
        }
        ws.Apply("Fillet", cs);
        return !cs.IsEmpty;
    }

    /// <summary>The polyline with its straight-straight corners rounded, or null when no corner fits.</summary>
    public static Polyline? Fillet(Polyline p, double radius)
    {
        var pts = p.Points;
        var n = pts.Count;
        var result = new Polyline { Closed = p.Closed };
        var changed = false;
        for (var i = 0; i < n; i++)
        {
            var corner = p.Closed || (i > 0 && i < n - 1);
            var prev = pts[(i + n - 1) % n];
            var cur = pts[i];
            var next = pts[(i + 1) % n];
            if (!corner || prev.Bulge != 0 || cur.Bulge != 0 || !TryFillet(prev, cur, next, radius, result))
                result.Points.Add(cur);
            else changed = true;
        }
        return changed ? result : null;
    }

    private static bool TryFillet(PolyPoint prev, PolyPoint cur, PolyPoint next, double radius, Polyline into)
    {
        var (ax, ay) = (cur.X - prev.X, cur.Y - prev.Y);
        var (bx, by) = (next.X - cur.X, next.Y - cur.Y);
        var (la, lb) = (Math.Sqrt(ax * ax + ay * ay), Math.Sqrt(bx * bx + by * by));
        if (la < 1e-9 || lb < 1e-9) return false;
        var (ux, uy, vx, vy) = (ax / la, ay / la, bx / lb, by / lb);
        var cross = ux * vy - uy * vx;
        var turn = Math.Atan2(cross, ux * vx + uy * vy);
        if (Math.Abs(turn) < 1e-6) return false;
        var d = radius * Math.Tan(Math.Abs(turn) / 2);
        if (d > la / 2 + 1e-9 || d > lb / 2 + 1e-9) return false;
        into.Points.Add(new PolyPoint(cur.X - ux * d, cur.Y - uy * d, cur.Z, Math.Tan(turn / 4)));
        into.Points.Add(new PolyPoint(cur.X + vx * d, cur.Y + vy * d, cur.Z));
        return true;
    }

    /// <summary>Adds a point list holding every crossing of the selected shapes with each other (and with themselves).</summary>
    public static void IntersectionPoints(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var shapes = Shapes(ws, entities);
        var points = new List<Point3>();
        for (var i = 0; i < shapes.Count; i++)
        {
            Intersections.Add(points, Intersections.Self(shapes[i], ws.Tolerance), ws.Tolerance);
            for (var j = i + 1; j < shapes.Count; j++) Intersections.Add(points, Intersections.Between(shapes[i], shapes[j], ws.Tolerance), ws.Tolerance);
        }
        if (points.Count == 0) return;
        var list = new PointListEntity();
        list.Points.AddRange(points);
        var cs = new ChangeSet { Select = new List<Entity> { list } };
        cs.Add(list);
        ws.Apply("Intersection points", cs);
    }

    /// <summary>Splits the selected shapes at their mutual crossings; the pieces replace the originals.</summary>
    public static void BreakAtIntersections(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var shapes = entities.Select(e => (Entity: e, Shapes: EntityConvert.ToPolylines(e, ws.Tolerance))).ToList();
        var all = shapes.SelectMany(s => s.Shapes).ToList();
        var cs = new ChangeSet();
        foreach (var (e, own) in shapes)
        {
            var pieces = new List<Polyline>();
            foreach (var shape in own)
            {
                var points = Intersections.Self(shape, ws.Tolerance);
                foreach (var other in all.Where(o => !ReferenceEquals(o, shape))) Intersections.Add(points, Intersections.Between(shape, other, ws.Tolerance), ws.Tolerance);
                pieces.AddRange(SplitAtPoints(shape, points, ws.Tolerance));
            }
            if (pieces.Count <= own.Count) continue;
            cs.Remove(e);
            pieces.ForEach(p => cs.Add(AsEntity(p)));
        }
        cs.Select = cs.Added.ToList();
        ws.Apply("Break at intersections", cs);
    }

    /// <summary>Breaks the selected polylines at the points of the selected point lists.</summary>
    public static void BreakAtPoints(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var points = entities.OfType<PointListEntity>().SelectMany(e => e.Points.Select(e.Transform.Transform)).ToList();
        var cs = new ChangeSet();
        foreach (var e in entities.OfType<PolylineEntity>())
        {
            var pieces = SplitAtPoints(EntityConvert.ToPolylines(e, ws.Tolerance)[0], points, ws.Tolerance);
            if (pieces.Count < 2) continue;
            cs.Remove(e);
            pieces.ForEach(p => cs.Add(AsEntity(p)));
        }
        cs.Select = cs.Added.ToList();
        ws.Apply("Break at points", cs);
    }

    /// <summary>The shape cut at the given points (points off the outline are ignored); a closed shape cut once becomes one open piece.</summary>
    public static List<Polyline> SplitAtPoints(Polyline shape, IEnumerable<Point3> points, double tolerance)
    {
        var total = shape.Length;
        var lengths = new List<double>();
        foreach (var p in points)
        {
            var (length, distance) = shape.Project(p, tolerance);
            if (distance > tolerance * 2) continue;
            if (shape.Closed ? length >= total - tolerance : length <= tolerance || length >= total - tolerance) continue;
            lengths.Add(length);
        }
        lengths.Sort();
        var cuts = new List<double>();
        foreach (var l in lengths)
            if (cuts.Count == 0 || l - cuts[^1] > tolerance) cuts.Add(l);
        if (cuts.Count == 0) return new List<Polyline> { shape };

        var open = shape;
        var origin = 0.0;
        if (shape.Closed)
        {
            origin = cuts[0];
            var turned = shape.RotateToLength(origin);
            open = new Polyline();
            open.Points.AddRange(turned.Points);
            open.Points.Add(new PolyPoint(turned.Points[0].X, turned.Points[0].Y, turned.Points[0].Z));
            cuts = cuts.Select(c => c - origin).Skip(1).ToList();
        }
        var pieces = new List<Polyline>();
        var done = 0.0;
        foreach (var c in cuts)
        {
            var (head, tail) = open.SplitAt(c - done);
            pieces.Add(head);
            open = tail;
            done = c;
        }
        pieces.Add(open);
        return pieces.Where(p => p.Points.Count >= 2).ToList();
    }

    // ------------------------------------------------------------------ convert

    /// <summary>Replaces lines, arcs, circles, rectangles, splines and text by polylines (new IDs).</summary>
    public static void ToPolylines(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var cs = new ChangeSet();
        foreach (var e in entities.Where(e => e is not PolylineEntity and not PointListEntity))
        {
            var shapes = EntityConvert.ToPolylines(e, ws.Tolerance);
            if (shapes.Count == 0) continue;
            cs.Remove(e);
            shapes.ForEach(p => cs.Add(AsEntity(p)));
        }
        cs.Select = cs.Added.ToList();
        ws.Apply("Convert to polylines", cs);
    }

    /// <summary>Replaces the closed selected shapes by regions (nested shapes become holes).</summary>
    public static void ToRegion(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var regions = EntityConvert.ToRegions(entities, ws.Tolerance);
        if (regions.Count == 0) return;
        var cs = new ChangeSet();
        foreach (var e in entities.Where(e => EntityConvert.ToPolylines(e, ws.Tolerance).Any(p => p.Closed))) cs.Remove(e);
        regions.ForEach(cs.Add);
        cs.Select = cs.Added.ToList();
        ws.Apply("Convert to region", cs);
    }

    // ------------------------------------------------------------------ polyline edits

    private static void EditPolylines(Workspace ws, string name, IEnumerable<Entity> entities, Func<Polyline, Polyline> edit)
    {
        var cs = new ChangeSet();
        foreach (var e in entities.OfType<PolylineEntity>())
        {
            var edited = AsEntity(edit(e.Shape));
            edited.Tag = e.Tag;
            edited.Transform = e.Transform;
            cs.Replace(e, edited);
        }
        ws.Apply(name, cs);
    }

    public static void Reverse(Workspace ws, IReadOnlyList<Entity> entities) => EditPolylines(ws, "Reverse", entities, Shapes2D.Reverse);

    public static void Clean(Workspace ws, IReadOnlyList<Entity> entities) =>
        EditPolylines(ws, "Clean", entities, p => Shapes2D.Clean(p, ws.Tolerance / 10));

    public static void ArcFit(Workspace ws, IReadOnlyList<Entity> entities, double tolerance) =>
        EditPolylines(ws, "Arc fit", entities, p => Shapes2D.ArcFit(p, tolerance));

    /// <summary>Makes the vertex nearest to `p` the first point of each selected closed polyline.</summary>
    public static void SetStartPoint(Workspace ws, IReadOnlyList<Entity> entities, Point3 p) =>
        EditPolylines(ws, "Set start point", entities.Where(e => e is PolylineEntity { Shape.Closed: true }), shape =>
        {
            var index = Enumerable.Range(0, shape.Points.Count).OrderBy(i => shape.Points[i].Position.DistanceTo(p)).First();
            return Shapes2D.SetStart(shape, index);
        });

    /// <summary>Puts a copy with back-tracking segments removed in the active layer (originals stay).</summary>
    public static void RemoveOverlaps(Workspace ws, IReadOnlyList<Entity> entities)
    {
        var cs = new ChangeSet();
        foreach (var e in entities.OfType<PolylineEntity>()) cs.Add(AsEntity(RemoveBacktracks(e.Shape, ws.Tolerance)));
        cs.Select = cs.Added.ToList();
        ws.Apply("Remove overlaps", cs);
    }

    /// <summary>Removes the tip B of a spike A-B-C where C lies back on the line AB (straight segments only).</summary>
    public static Polyline RemoveBacktracks(Polyline p, double tolerance)
    {
        var pts = p.Points.ToList();
        var changed = true;
        while (changed && pts.Count > 2)
        {
            changed = false;
            for (var i = 0; i + 2 < pts.Count; i++)
            {
                var (a, b, c) = (pts[i], pts[i + 1], pts[i + 2]);
                if (a.Bulge != 0 || b.Bulge != 0) continue;
                var (ux, uy) = (b.X - a.X, b.Y - a.Y);
                var (vx, vy) = (c.X - b.X, c.Y - b.Y);
                var (lu, lv) = (Math.Sqrt(ux * ux + uy * uy), Math.Sqrt(vx * vx + vy * vy));
                if (lu < tolerance || lv < tolerance) continue;
                if (Math.Abs(ux * vy - uy * vx) > tolerance * Math.Max(lu, lv) || ux * vx + uy * vy >= 0) continue;
                pts.RemoveAt(i + 1); // the spike tip B drops out: A goes straight to C
                changed = true;
                break;
            }
        }
        var result = new Polyline { Closed = p.Closed };
        result.Points.AddRange(pts);
        return result;
    }

    // ------------------------------------------------------------------ information

    /// <summary>Logs the distance and the deltas between two points.</summary>
    public static string Measure(Workspace ws, Point3 a, Point3 b)
    {
        var text = $"Distance {RowText.Number(Math.Round(a.DistanceTo(b), 6))}, dX {RowText.Number(Math.Round(b.X - a.X, 6))}, dY {RowText.Number(Math.Round(b.Y - a.Y, 6))}, dZ {RowText.Number(Math.Round(b.Z - a.Z, 6))}";
        ws.Log(Severity.Info, text, null, 2);
        return text;
    }

    /// <summary>Logs the extents of the entities.</summary>
    public static string Extremas(Workspace ws, IEnumerable<Entity> entities)
    {
        var box = ExtentsOf(ws, entities);
        if (box.IsEmpty) return "Nothing selected.";
        string N(double v) => RowText.Number(Math.Round(v, 6));
        var text = $"Extremas X {N(box.Min.X)} to {N(box.Max.X)}, Y {N(box.Min.Y)} to {N(box.Max.Y)}, Z {N(box.Min.Z)} to {N(box.Max.Z)}; width {N(box.Width)}, height {N(box.Height)}";
        ws.Log(Severity.Info, text, null, 2);
        return text;
    }

    // ------------------------------------------------------------------ clipboard

    /// <summary>The entities as drawing-file text for the clipboard.</summary>
    public static string CopyText(IEnumerable<Entity> entities)
    {
        var d = new Drawing();
        foreach (var e in entities) d.AddEntity(EntityTransform.Copy(e));
        return DrawingFile.ToJson(d);
    }

    /// <summary>Adds the entities of clipboard text to the active layer; false when the text is not a CutSense selection.</summary>
    public static bool Paste(Workspace ws, string text)
    {
        List<Entity> pasted;
        try { pasted = DrawingFile.FromJson(text).AllEntities.ToList(); }
        catch (FileFormatException) { return false; }
        if (pasted.Count == 0) return false;
        var cs = new ChangeSet();
        foreach (var e in pasted)
        {
            e.Id = 0;
            cs.Add(e);
        }
        cs.Select = pasted;
        ws.Apply("Paste", cs);
        return true;
    }
}
