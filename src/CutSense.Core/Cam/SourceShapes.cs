// WHAT: Collects the source shapes of a MOP from its Primitive IDs as polylines in drawing
// coordinates, with the warnings the common model requires (cam-operations-common.md, "Source objects").
// HOW: Entities that cannot be a source (point lists, text until the font engine exists, splines until
// they are evaluated) are skipped with a warning. IDs that no longer exist are reported as missing.
using CutSense.Core.Geometry;
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class SourceShapes
{
    /// <summary>Reports the source groups and source objects that no longer exist.</summary>
    public static void MissingWarnings(Drawing drawing, Mop mop, ICollection<string> target)
    {
        foreach (var id in mop.MissingGroups(drawing)) target.Add($"Source group {id} no longer exists.");
        foreach (var id in mop.MissingSources(drawing).Distinct()) target.Add($"Source object {id} no longer exists.");
    }

    // WHAT: The MOP's source shapes as polylines; missing sources are reported through MissingWarnings
    // and skipped silently in the loop below.
    // HOW: When `errors` is given, the missing-source reports and the "no valid source shapes" report go
    // there instead of `warnings` (the agent validate tool maps them to error severity); generation
    // callers pass nothing and see the same warnings as before. Unusable entities always warn.
    public static List<Polyline> Collect(Drawing drawing, Mop mop, ICollection<string> warnings, double tolerance, ICollection<string>? errors = null)
    {
        var shapes = new List<Polyline>();
        MissingWarnings(drawing, mop, errors ?? warnings);
        foreach (var id in mop.SourceIds(drawing))
        {
            var entity = drawing.FindEntity(id);
            if (entity is null) continue;
            var found = EntityConvert.ToPolylines(entity, tolerance);
            if (found.Count == 0) warnings.Add($"{entity.Label} cannot be used as a source and is ignored.");
            shapes.AddRange(found);
        }
        if (shapes.Count == 0) (errors ?? warnings).Add($"{mop.Name}: no valid source shapes.");
        return shapes;
    }
}
