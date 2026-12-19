// WHAT: The read-only `measure` and `validate` agent tools: geometry totals of entities and the
// MOP problems that block or spoil toolpath generation, without running generation.
// HOW: measure flattens each entity's outlines (EntityConvert.ToPolylines + Flatten at the PrintPdf
// tolerance) for length and nests the closed outlines per entity (Shapes2D.Nest, SignedArea) so
// holes subtract from the outer area. validate reuses the generation inputs read-only
// (SourceShapes warnings, MopContext.ToolError, Workspace.ToolpathStateFor), so its findings match
// what generation would do; the document, its revision and the undo stack are untouched.
using System.Text.Json.Nodes;
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Core.Agent;

public static class CheckTools
{
    // WHAT: Flattening tolerance of measure and of the validate outline checks: the 0.01 mm the
    // print/render callers use (PrintPdf), independent of the document units.
    private const double FlatTolerance = 0.01;

    public static void Register(AgentSession session)
    {
        session.Register(ReadTools.Read("measure",
            "Measures entities by ids (entity ids, entity:N references or entity:A..B ranges). Returns count, bbox [minX,minY,minZ,maxX,maxY,maxZ], size [dx,dy,dz], center [x,y,z], length (sum of flattened outline lengths), area (sum of closed-outline areas, holes subtracted), closed_count, open_count, and entities [{ref,length,area,closed}] when at most 20 entities are measured.",
            ReadTools.Schema(
                ReadTools.P("ids", "array", "Entity IDs, entity:N references or entity:A..B ranges to measure.",
                    items: new JsonObject { ["type"] = ReadTools.Types("integer", "string") }, required: true)),
            Measure, "Measure entities"));
        session.Register(ReadTools.Read("validate",
            "Validates MOPs without generating toolpaths: ref mop:N or part:N selects one MOP or part, omitted validates all MOPs of all parts. Returns issues [{severity (error|warning), ref (mop:N), message}], error_count and warning_count.",
            ReadTools.Schema(
                ReadTools.P("ref", "string", "MOP or part reference: mop:N or part:N; omit to validate all MOPs.")),
            Validate, "Validate machining"));
    }

    // ------------------------------------------------------------------ measure

    private static JsonObject Measure(Workspace ws, JsonObject args)
    {
        var entities = CadTools.Entities(ws, args, "ids");
        var box = Box3.Empty;
        double length = 0, area = 0;
        var closedCount = 0;
        var items = new JsonArray();
        foreach (var e in entities)
        {
            box = box.Union(e.Extents());
            var polys = EntityConvert.ToPolylines(e, FlatTolerance);
            var len = polys.Sum(FlattenedLength);
            var entityArea = ClosedArea(polys);
            var closed = polys.Count > 0 && polys.All(p => p.Closed);
            if (closed) closedCount++;
            length += len;
            area += entityArea;
            items.Add(new JsonObject
            {
                ["ref"] = $"entity:{e.Id}", ["length"] = R(len), ["area"] = R(entityArea), ["closed"] = closed,
            });
        }
        var effective = box.IsEmpty ? new Box3(new Point3(0, 0, 0), new Point3(0, 0, 0)) : box;
        var result = new JsonObject
        {
            ["count"] = entities.Count,
            ["bbox"] = ReadTools.BboxArray(effective),
            ["size"] = new JsonArray(R(effective.Width), R(effective.Height), R(effective.Depth)),
            ["center"] = new JsonArray(R(effective.Center.X), R(effective.Center.Y), R(effective.Center.Z)),
            ["length"] = R(length),
            ["area"] = R(area),
            ["closed_count"] = closedCount,
            ["open_count"] = entities.Count - closedCount,
        };
        if (entities.Count <= 20) result["entities"] = items;
        return result;
    }

    private static double FlattenedLength(Polyline p)
    {
        var pts = p.Flatten(FlatTolerance);
        var sum = 0.0;
        for (var i = 1; i < pts.Count; i++) sum += pts[i - 1].DistanceTo(pts[i]);
        return sum;
    }

    /// <summary>Area of one entity's closed outlines: nested outers minus their holes (a region's area).</summary>
    private static double ClosedArea(List<Polyline> polys)
    {
        var closed = polys.Where(p => p.Closed && p.Points.Count > 0).ToList();
        if (closed.Count == 0) return 0;
        var area = 0.0;
        foreach (var (outer, holes) in Shapes2D.Nest(closed, FlatTolerance))
            area += Math.Abs(Shapes2D.SignedArea(outer)) - holes.Sum(h => Math.Abs(Shapes2D.SignedArea(h)));
        return Math.Max(0, area);
    }

    private static double R(double v) => Math.Round(v, 6);

    // ------------------------------------------------------------------ validate

    private static JsonObject Validate(Workspace ws, JsonObject args)
    {
        var d = ws.Drawing;
        var reference = args["ref"]?.GetValue<string>();
        var targets = new List<(Part Part, Mop Mop)>();
        if (string.IsNullOrWhiteSpace(reference))
        {
            foreach (var part in d.Machining.Parts)
                foreach (var mop in part.Mops) targets.Add((part, mop));
        }
        else
        {
            var (kind, id, _) = ReadTools.SplitName(reference);
            switch (kind)
            {
                case "mop":
                    var mop = ReadTools.FindMop(d, id) ?? throw ReadTools.Missing(reference);
                    targets.Add((d.Machining.PartOf(mop)!, mop));
                    break;
                case "part":
                    var part = d.Machining.Parts.FirstOrDefault(p => p.Id == id) ?? throw ReadTools.Missing(reference);
                    foreach (var m in part.Mops) targets.Add((part, m));
                    break;
                default: throw new ArgumentException($"Unknown reference '{reference}'.");
            }
        }
        var issues = new JsonArray();
        foreach (var (part, mop) in targets) ValidateMop(ws, part, mop, issues);
        var list = issues.Select(i => i!.AsObject()).ToList();
        return new JsonObject
        {
            ["issues"] = issues,
            ["error_count"] = list.Count(i => (string?)i["severity"] == "error"),
            ["warning_count"] = list.Count(i => (string?)i["severity"] == "warning"),
        };
    }

    private static void ValidateMop(Workspace ws, Part part, Mop mop, JsonArray issues)
    {
        var d = ws.Drawing;
        void Issue(string severity, string message) => issues.Add(new JsonObject
        {
            ["severity"] = severity, ["ref"] = $"mop:{mop.Id}", ["message"] = message,
        });

        if (mop.Type != MopType.NcFile)
        {
            if (mop.PrimitiveIds.Count == 0 && mop.GroupIds.Count == 0)
            {
                Issue("error", $"{mop.Name}: no sources.");
            }
            else if (mop.Type is MopType.Profile or MopType.Pocket or MopType.Engrave or MopType.VCarve or MopType.Lathe)
            {
                // The generators of these types collect sources through SourceShapes.Collect; its
                // errors list carries the missing-source and no-valid-shapes reports as errors.
                var warnings = new List<string>();
                var errors = new List<string>();
                SourceShapes.Collect(d, mop, warnings, FlatTolerance, errors);
                foreach (var message in errors) Issue("error", message);
                foreach (var w in warnings) Issue("warning", w);
            }
            else
            {
                // Drill and Profile3D collect their sources themselves (holes, surfaces); only
                // existence is checked here, through the same SourceShapes missing reports.
                var errors = new List<string>();
                SourceShapes.MissingWarnings(d, mop, errors);
                foreach (var message in errors) Issue("error", message);
            }

            // Pocket and V-carve generators keep only closed shapes (PocketGenerator, VCarveGenerator):
            // an open source shape is ignored there, so it is an error here.
            if (mop.Type is MopType.Pocket or MopType.VCarve)
                foreach (var id in mop.SourceIds(d))
                {
                    var e = d.FindEntity(id);
                    if (e is not null && EntityConvert.ToPolylines(e, FlatTolerance).Any(s => !s.Closed))
                        Issue("error", $"{e.Label} (entity:{e.Id}) is an open shape; a {mop.Type} MOP needs closed shapes.");
                }
        }

        if (mop.Type is not (MopType.NcFile or MopType.Lathe))
        {
            var ctx = ws.ContextFor(part, mop);
            if (ctx.ToolError(ws.ToolsFor(ctx)) is { } error) Issue("error", error);
        }

        if (mop.Enabled)
        {
            switch (ws.ToolpathStateFor(mop))
            {
                case ToolpathState.None: Issue("warning", $"{mop.Name}: no toolpath."); break;
                case ToolpathState.Stale: Issue("warning", $"{mop.Name}: toolpath is stale."); break;
            }
        }
    }
}
