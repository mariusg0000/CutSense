// WHAT: The default content of the drawing-view toolbox and the edit operations on its ordered list of command ids.
// HOW: Pure list logic over Options.Toolboxes (one List<string> per workspace id); the UI calls these and rebuilds the buttons.
namespace CutSense.Core.Session;

public static class ToolboxLayout
{
    /// <summary>Default toolbox per workspace id.</summary>
    public static readonly Dictionary<string, string[]> Defaults = new()
    {
        ["ws.design"] = new[]
        {
            "draw.polyline", "draw.rectangle", "draw.circle", "draw.arc", "draw.line", "draw.text",
            "tx.move", "tx.rotate", "sh.offset", "sh.join",
        },
        ["ws.machining"] = new[]
        {
            "mop.Profile", "mop.Pocket", "mop.Drill", "mop.Engrave", "mop.VCarve", "tab.auto", "mach.generate",
        },
        ["ws.output"] = new[] { "mach.produce", "mach.editGcode", "file.exportDxf" },
    };

    public static Dictionary<string, List<string>> NewToolboxes() =>
        Defaults.ToDictionary(kv => kv.Key, kv => new List<string>(kv.Value));

    public static void Add(List<string> ids, string id)
    {
        if (!ids.Contains(id)) ids.Add(id);
    }

    public static void Remove(List<string> ids, string id) => ids.Remove(id);

    /// <summary>Moves the id by delta places, clamped at both ends; unknown ids are ignored.</summary>
    public static void Move(List<string> ids, string id, int delta)
    {
        var i = ids.IndexOf(id);
        if (i < 0) return;
        var j = Math.Clamp(i + delta, 0, ids.Count - 1);
        ids.RemoveAt(i);
        ids.Insert(j, id);
    }

    public static void Reset(List<string> ids, string workspaceId)
    {
        ids.Clear();
        ids.AddRange(Defaults[workspaceId]);
    }
}
