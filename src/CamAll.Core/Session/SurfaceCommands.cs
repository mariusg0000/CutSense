// WHAT: Draw - Surface commands: insert meshes from files into the active layer, export visible surfaces to STL
// (cad-surface-bitmap.md, io-formats.md).
// HOW: Each command is one undo step through Workspace.Apply; file problems surface as exceptions the caller logs.
using CamAll.Core.Io;
using CamAll.Core.Model;

namespace CamAll.Core.Session;

public static class SurfaceCommands
{
    /// <summary>Inserts the meshes of an STL, 3DS, RAW or text file; returns the triangle count.</summary>
    public static int InsertFromFile(Workspace ws, string path, double stepResolution = 0.05)
    {
        var warnings = new List<string>();
        var surfaces = MeshFiles.Read(path, warnings, stepResolution, ws.Drawing.Units == Units.Inch);
        foreach (var w in warnings) ws.Log(Severity.Warning, w);
        if (surfaces.Count == 0) throw new InvalidOperationException("The file holds no triangles.");
        var cs = new ChangeSet();
        foreach (var s in surfaces) cs.Add(s);
        cs.Select = surfaces.Cast<Entity>().ToList();
        ws.Apply("Insert surface", cs);
        return surfaces.Sum(s => s.TriangleCount);
    }

    public static IReadOnlyList<SurfaceEntity> Visible(Drawing d) =>
        d.Layers.Where(l => l.Visible).SelectMany(l => l.Entities).OfType<SurfaceEntity>().ToList();
}
