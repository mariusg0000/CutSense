// WHAT: Collects the source shapes of a MOP from its Primitive IDs as polylines in drawing
// coordinates, with the warnings the common model requires (cam-operations-common.md, "Source objects").
// HOW: Entities that cannot be a source (point lists, text until the font engine exists, splines until
// they are evaluated) are skipped with a warning. IDs that no longer exist are reported as missing.
using CamAll.Core.Geometry;
using CamAll.Core.Model;

namespace CamAll.Core.Cam;

public static class SourceShapes
{
    public static List<Polyline> Collect(Drawing drawing, Mop mop, ICollection<string> warnings, double tolerance)
    {
        var shapes = new List<Polyline>();
        foreach (var id in mop.PrimitiveIds)
        {
            var entity = drawing.FindEntity(id);
            if (entity is null)
            {
                warnings.Add($"Source object {id} no longer exists.");
                continue;
            }
            var found = EntityConvert.ToPolylines(entity, tolerance);
            if (found.Count == 0) warnings.Add($"{entity.Label} cannot be used as a source and is ignored.");
            shapes.AddRange(found);
        }
        if (shapes.Count == 0) warnings.Add($"{mop.Name}: no valid source shapes.");
        return shapes;
    }
}
