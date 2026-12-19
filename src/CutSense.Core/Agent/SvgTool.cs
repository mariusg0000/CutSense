// WHAT: The read-only `render_svg` agent tool (platform-agent-mcp.md, "Visual output for agents"): an SVG
// string of the visible entities in a scope (and optionally their stored toolpaths) for text-only clients.
// HOW: Entities are flattened as in PrintPdf (EntityConvert.ToPolylines + Flatten, visible entity on a
// visible layer, a white layer drawn black); feed toolpath moves go through ToolpathGeometry.ToPolylines
// and are flattened the same way, rapids are dashed segments between successive positions and drills are
// circles. One tolerance (from the diagonal of everything drawn) serves both. All content is emitted in
// drawing coordinates inside a scale(1,-1) group so the image is Y-up; labels counter-flip to stay upright.
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Core.Agent;

public static class SvgTool
{
    private const int MaxEntities = 1000;

    public static void Register(AgentSession session)
    {
        session.Register(ReadTools.Read("render_svg",
            "Renders the visible entities in a scope (or the given ids) as an SVG string in drawing units with Y up, for text-only clients. " +
            "Parameters: scope (\"document\" by default, layer:N, group:N, part:N, mop:N or entity:N; ignored when ids is given), ids (entity IDs, entity:N references or entity:A..B ranges; overrides scope), " +
            "labels (entity number labels, default true) and toolpaths (stored toolpaths of the scoped MOPs, default false). " +
            "Returns svg (the SVG markup; one group id=\"entity:N\" with data-layer=\"layer:M\" per entity, layer colours, non-scaling strokes, dashed toolpath rapids when toolpaths is true), " +
            "count (entities rendered) and bbox [minX,minY,minZ,maxX,maxY,maxZ] of the rendered entities (null when none are rendered). " +
            "At most 1000 visible entities are rendered; use a narrower scope or ids beyond that.",
            ReadTools.Schema(
                ReadTools.P("scope", "string", "Scope: \"document\" (default), layer:N, group:N, part:N, mop:N or entity:N; ignored when ids is given.", def: "document"),
                ReadTools.P("ids", "array", "Entity IDs, entity:N references or entity:A..B ranges to render; when present overrides scope.",
                    items: new JsonObject { ["type"] = ReadTools.Types("integer", "string") }),
                ReadTools.P("labels", "boolean", "Draw the entity number at each entity's centre.", def: true),
                ReadTools.P("toolpaths", "boolean", "Also draw the stored toolpaths of the scoped MOPs (rapids dashed).", def: false)),
            Render, "Render SVG"));
    }

    // ------------------------------------------------------------------ render

    private static JsonObject Render(Workspace ws, JsonObject args)
    {
        var d = ws.Drawing;
        var scopeText = args["scope"]?.GetValue<string>() ?? "document";
        var labels = args["labels"]?.GetValue<bool>() ?? true;
        var wantToolpaths = args["toolpaths"]?.GetValue<bool>() ?? false;

        var hasIds = args["ids"] is JsonArray;
        var inScope = hasIds ? CadTools.Entities(ws, args, "ids") : ReadTools.Scope(ws, scopeText).ToList();
        var rendered = inScope
            .Where(e => e.Visible && ReadTools.LayerOf(ws, e).Visible)
            .GroupBy(e => e.Id).Select(g => g.First()).ToList();
        if (rendered.Count > MaxEntities)
            throw new ArgumentException($"Too many visible entities to render: {rendered.Count} (limit {MaxEntities}). Use a narrower scope or ids to render fewer entities.");

        var extents = rendered.Select(e => e.Extents()).ToList();
        var entityBox = extents.Aggregate(Box3.Empty, (box, x) => box.Union(x));

        // Per scoped MOP with a stored toolpath: the feed polylines (stored path and its FollowUp chain),
        // the rapid segments and the drill points, all in drawing coordinates.
        var mopDrawings = new List<(Mop Mop, List<Polyline> Feed, List<(Point3 From, Point3 To)> Rapids, List<Point3> Drills)>();
        if (wantToolpaths)
        {
            foreach (var mop in MopsForToolpaths(ws, scopeText, hasIds, rendered))
            {
                if (!ws.Toolpaths.TryGetValue(mop, out var stored)) continue;
                var feed = new List<Polyline>();
                var rapids = new List<(Point3 From, Point3 To)>();
                var drills = new List<Point3>();
                for (Toolpath? p = stored; p is not null; p = p.FollowUp)
                {
                    feed.AddRange(ToolpathGeometry.ToPolylines(p));
                    Point3? at = null;
                    foreach (var move in p.Moves)
                    {
                        if (move.Type == MoveType.Rapid && at is { } from) rapids.Add((from, move.End));
                        else if (move.Type == MoveType.Drill) drills.Add(move.End);
                        if (move.Type != MoveType.Script) at = move.End;
                    }
                }
                mopDrawings.Add((mop, feed, rapids, drills));
            }
        }

        // Bounds of everything drawn (entity extents, toolpath polylines, rapid and drill points);
        // the one flattening tolerance is derived from their diagonal.
        var box = entityBox;
        foreach (var (_, feed, rapids, drills) in mopDrawings)
        {
            foreach (var poly in feed) box = box.Union(poly.Extents());
            foreach (var (from, to) in rapids) box = box.Include(from).Include(to);
            foreach (var hole in drills) box = box.Include(hole);
        }
        var tol = box.IsEmpty ? 0.001 : Math.Max(Diagonal(box) * 0.0005, 0.001);
        var outlines = rendered.Select(e => EntityConvert.ToPolylines(e, tol)
            .Select(p => (Points: (IReadOnlyList<Point3>)p.Flatten(tol), p.Closed)).ToList()).ToList();
        var toolpathsDrawn = mopDrawings.Any(m => m.Feed.Count > 0 || m.Rapids.Count > 0 || m.Drills.Count > 0);
        if (rendered.Count == 0 && !toolpathsDrawn)
            throw new ArgumentException($"Nothing visible to render in {(hasIds ? "ids" : scopeText)}.");

        // Number formatting: 3 decimals in mm drawings, 4 in inch; no trailing zeros beyond that.
        var decimals = d.Units == Units.Inch ? 4 : 3;
        string N(double v)
        {
            var r = Math.Round(v, decimals);
            if (r == 0) r = 0;
            return r.ToString(decimals == 4 ? "0.####" : "0.###", CultureInfo.InvariantCulture);
        }
        string D(IReadOnlyList<Point3> pts, bool closed)
        {
            var draw = closed && pts.Count > 1 && pts[^1].Equals(pts[0]) ? pts.Take(pts.Count - 1).ToList() : pts;
            var path = new StringBuilder("M ").Append(N(draw[0].X)).Append(' ').Append(N(draw[0].Y));
            foreach (var pt in draw.Skip(1)) path.Append(" L ").Append(N(pt.X)).Append(' ').Append(N(pt.Y));
            if (closed && draw.Count > 1) path.Append(" Z");
            return path.ToString();
        }

        if (box.IsEmpty) box = new Box3(new Point3(0, 0, 0), new Point3(0, 0, 0));
        var diag = Math.Sqrt(box.Width * box.Width + box.Height * box.Height);
        var margin = diag == 0 ? 1.0 : 0.02 * Math.Max(box.Width, box.Height);
        var fontSize = diag > 0 ? diag / 60 : 1;
        var dash = diag > 0 ? diag / 50 : 1;
        var drillR = diag > 0 ? diag / 100 : 1;

        var svg = new StringBuilder();
        svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"")
            .Append(N(box.Min.X - margin)).Append(' ').Append(N(-(box.Max.Y + margin))).Append(' ')
            .Append(N(box.Width + 2 * margin)).Append(' ').Append(N(box.Height + 2 * margin)).Append("\">");
        svg.Append("<g transform=\"scale(1,-1)\">");

        // Stroke and fill live on the entity group (paths inherit them); vector-effect is not inherited,
        // so it stays on each path.
        for (var i = 0; i < rendered.Count; i++)
        {
            var e = rendered[i];
            var layer = ReadTools.LayerOf(ws, e);
            var stroke = layer.Color == new Rgb(255, 255, 255) ? "#000000" : $"#{layer.Color.R:x2}{layer.Color.G:x2}{layer.Color.B:x2}";
            svg.Append("<g id=\"entity:").Append(e.Id).Append("\" data-layer=\"layer:").Append(layer.Id)
                .Append("\" stroke=\"").Append(stroke).Append("\" fill=\"none\">");
            foreach (var (pts, closed) in outlines[i])
            {
                if (pts.Count == 0) continue;
                svg.Append("<path d=\"").Append(D(pts, closed)).Append("\" vector-effect=\"non-scaling-stroke\"/>");
            }
            if (labels && !extents[i].IsEmpty)
            {
                var c = extents[i].Center;
                // Counter-flip around the centre so the number stays upright inside the flipped group.
                svg.Append("<text x=\"").Append(N(c.X)).Append("\" y=\"").Append(N(c.Y))
                    .Append("\" font-size=\"").Append(N(fontSize)).Append("\" text-anchor=\"middle\" dominant-baseline=\"central\" fill=\"#000000\"")
                    .Append(" transform=\"translate(").Append(N(c.X)).Append(' ').Append(N(c.Y)).Append(") scale(1,-1) translate(")
                    .Append(N(-c.X)).Append(' ').Append(N(-c.Y)).Append(")\">").Append(e.Id).Append("</text>");
            }
            svg.Append("</g>");
        }

        if (toolpathsDrawn)
        {
            svg.Append("<g id=\"toolpaths\" fill=\"none\">");
            foreach (var (mop, feed, rapids, drills) in mopDrawings)
            {
                svg.Append("<g id=\"mop:").Append(mop.Id).Append("\">");
                foreach (var poly in feed)
                {
                    var pts = poly.Flatten(tol);
                    if (pts.Count == 0) continue;
                    svg.Append("<path d=\"").Append(D(pts, poly.Closed))
                        .Append("\" stroke=\"#ff0000\" vector-effect=\"non-scaling-stroke\"/>");
                }
                foreach (var (from, to) in rapids)
                {
                    svg.Append("<path d=\"").Append(D(new[] { from, to }, false))
                        .Append("\" stroke=\"#808080\" vector-effect=\"non-scaling-stroke\" stroke-dasharray=\"")
                        .Append(N(dash)).Append(' ').Append(N(dash)).Append("\"/>");
                }
                foreach (var hole in drills)
                {
                    svg.Append("<circle cx=\"").Append(N(hole.X)).Append("\" cy=\"").Append(N(hole.Y))
                        .Append("\" r=\"").Append(N(drillR))
                        .Append("\" stroke=\"#ff0000\" vector-effect=\"non-scaling-stroke\"/>");
                }
                svg.Append("</g>");
            }
            svg.Append("</g>");
        }
        svg.Append("</g></svg>");

        return new JsonObject
        {
            ["svg"] = svg.ToString(),
            ["count"] = rendered.Count,
            ["bbox"] = entityBox.IsEmpty ? null : ReadTools.BboxArray(entityBox),
        };
    }

    private static IEnumerable<Mop> MopsForToolpaths(Workspace ws, string scopeText, bool hasIds, List<Entity> rendered)
    {
        var d = ws.Drawing;
        if (!hasIds)
        {
            var (kind, id, _) = ReadTools.SplitName(scopeText);
            switch (kind)
            {
                case "document":
                    return d.Machining.AllMops.ToList();
                case "part":
                    var part = d.Machining.Parts.FirstOrDefault(p => p.Id == id) ?? throw ReadTools.Missing(scopeText);
                    return part.Mops.ToList();
                case "mop":
                    var mop = ReadTools.FindMop(d, id) ?? throw ReadTools.Missing(scopeText);
                    return new[] { mop };
            }
        }
        // layer, group and entity scopes, and ids: MOPs with a source entity in the rendered set
        // (Scope has already validated layer/group/entity references).
        var ids = rendered.Select(e => e.Id).ToHashSet();
        return d.Machining.AllMops.Where(m => m.SourceIds(d).Any(ids.Contains)).ToList();
    }

    private static double Diagonal(Box3 box) =>
        Math.Sqrt(box.Width * box.Width + box.Height * box.Height + box.Depth * box.Depth);
}
