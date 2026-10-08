// WHAT: Drawing tree operations (document-model.md, cam-operations-common.md): new/active/hidden layers,
// moving entities between layers, renaming, Parts, reordering and moving MOPs, copying MOPs through the
// clipboard and Paste format.
// HOW: Every command is one undo step through Workspace.Do. MOPs travel as the MOP JSON of the drawing
// file wrapped in {"cutsenseMops": [...]} so pasting works across drawings and running instances; source
// entity IDs are kept as they are. Paste format copies the property values and preset of the first
// copied MOP to the targets, but never their name, source IDs or start point.
using System.Text.Json;
using System.Text.Json.Nodes;
using CutSense.Core.Io;
using CutSense.Core.Model;

namespace CutSense.Core.Session;

public static class TreeCommands
{
    private const string MopMarker = "cutsenseMops";

    // ---------------------------------------------------------------- layers

    public static Layer AddLayer(Workspace ws, string name)
    {
        var d = ws.Drawing;
        var previous = d.ActiveLayer;
        var layer = new Layer(name) { Color = ws.Options.DefaultLayerColor };
        d.Register(layer);
        ws.Do("New layer", () => { d.Layers.Add(layer); d.SetActiveLayer(layer); }, () =>
        {
            d.Layers.Remove(layer);
            d.SetActiveLayer(previous);
        });
        return layer;
    }

    public static void SetActive(Workspace ws, Layer layer)
    {
        var previous = ws.Drawing.ActiveLayer;
        if (previous == layer) return;
        ws.Do("Set active layer", () => ws.Drawing.SetActiveLayer(layer), () => ws.Drawing.SetActiveLayer(previous));
    }

    /// <summary>Shows only `layer`.</summary>
    public static void HideAllBut(Workspace ws, Layer layer) => SetVisible(ws, "Hide other layers", l => l == layer);

    public static void ShowAll(Workspace ws) => SetVisible(ws, "Show all layers", _ => true);

    private static void SetVisible(Workspace ws, string name, Func<Layer, bool> visible)
    {
        var layers = ws.Drawing.Layers.ToList();
        var old = layers.Select(l => l.Visible).ToList();
        ws.Do(name, () => layers.ForEach(l => l.Visible = visible(l)), () =>
        {
            for (var i = 0; i < layers.Count; i++) layers[i].Visible = old[i];
        });
    }

    /// <summary>Moves entities to `layer`, keeping their IDs (so MOPs still find them).</summary>
    public static void MoveToLayer(Workspace ws, IEnumerable<Entity> entities, Layer layer)
    {
        var d = ws.Drawing;
        var moves = entities.Select(e => (Entity: e, From: d.Layers.First(l => l.Entities.Contains(e)))).Where(m => m.From != layer).ToList();
        if (moves.Count == 0) return;
        var index = moves.Select(m => m.From.Entities.IndexOf(m.Entity)).ToList();
        ws.Do("Move to layer", () =>
        {
            foreach (var m in moves) m.From.Entities.Remove(m.Entity);
            foreach (var m in moves) layer.Entities.Add(m.Entity);
        }, () =>
        {
            foreach (var m in moves) layer.Entities.Remove(m.Entity);
            for (var i = moves.Count - 1; i >= 0; i--) moves[i].From.Entities.Insert(index[i], moves[i].Entity);
        });
    }

    // ---------------------------------------------------------------- rename, parts

    public static void Rename(Workspace ws, object node, string name)
    {
        name = name.Trim();
        if (name == "") throw new ArgumentException("A name cannot be empty.");
        switch (node)
        {
            case Layer l: ws.Set("Name", () => l.Name, v => l.Name = v, name); break;
            case Part p: ws.Set("Name", () => p.Name, v => p.Name = v, name); break;
            case Mop m: ws.Set("Name", () => m.Name, v => m.Name = v, name); break;
            case EntityGroup g: ws.Set("Name", () => g.Name, v => g.Name = v, name); break;
            default: throw new ArgumentException("This node cannot be renamed.");
        }
    }

    public static string NameOf(object node) => node switch { Layer l => l.Name, Part p => p.Name, Mop m => m.Name, EntityGroup g => g.Name, _ => "" };

    /// <summary>Adds an empty Part that receives the next new MOPs.</summary>
    public static Part AddPart(Workspace ws)
    {
        var machining = ws.Drawing.Machining;
        var previous = machining.ActivePart;
        var part = new Part($"Part{machining.Parts.Count + 1}");
        machining.Register(part);
        ws.Do("New part", () => { machining.Parts.Add(part); machining.ActivePart = part; }, () =>
        {
            machining.Parts.Remove(part);
            machining.ActivePart = previous;
        });
        return part;
    }

    public static void SetActivePart(Workspace ws, Part part)
    {
        var machining = ws.Drawing.Machining;
        var previous = machining.ActivePart;
        ws.Do("Set active part", () => machining.ActivePart = part, () => machining.ActivePart = previous);
    }

    // ---------------------------------------------------------------- MOP order

    /// <summary>Moves a MOP to `index` of `target` (clamped); changes the order of the gcode.</summary>
    public static void MoveMop(Workspace ws, Mop mop, Part target, int index)
    {
        var machining = ws.Drawing.Machining;
        var from = machining.Parts.First(p => p.Mops.Contains(mop));
        var oldIndex = from.Mops.IndexOf(mop);
        ws.Do("Move MOP", () =>
        {
            from.Mops.Remove(mop);
            target.Mops.Insert(Math.Clamp(index, 0, target.Mops.Count), mop);
        }, () =>
        {
            target.Mops.Remove(mop);
            from.Mops.Insert(oldIndex, mop);
        });
    }

    /// <summary>Moves a MOP one place up (-1) or down (+1) inside its Part.</summary>
    public static void Nudge(Workspace ws, Mop mop, int direction)
    {
        var part = ws.Drawing.Machining.Parts.First(p => p.Mops.Contains(mop));
        var target = part.Mops.IndexOf(mop) + direction;
        if (target < 0 || target >= part.Mops.Count) return;
        MoveMop(ws, mop, part, target);
    }

    // ---------------------------------------------------------------- MOP clipboard

    public static string CopyMopsText(IEnumerable<Mop> mops) =>
        new JsonObject { [MopMarker] = new JsonArray(mops.Select(MachiningJson.MopToJson).ToArray()) }.ToJsonString();

    /// <summary>Source MOPs of clipboard text, or an empty list when the text holds none.</summary>
    public static List<Mop> ParseMops(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is JsonObject o && o[MopMarker] is JsonArray array)
                return array.Select(n => MachiningJson.ReadMop((JsonObject)JsonNode.Parse(n!.ToJsonString())!)).ToList();
        }
        catch (JsonException) { }
        catch (InvalidCastException) { }
        return new List<Mop>();
    }

    /// <summary>Appends copies of the clipboard MOPs to `part`; false when the text holds no MOPs.</summary>
    public static bool PasteMops(Workspace ws, string text, Part part)
    {
        var mops = ParseMops(text);
        if (mops.Count == 0) return false;
        foreach (var mop in mops)
        {
            mop.Id = 0;
            ws.Drawing.Machining.Register(mop);
        }
        ws.Do("Paste MOPs", () => part.Mops.AddRange(mops), () => mops.ForEach(m => part.Mops.Remove(m)));
        return true;
    }

    /// <summary>Copies property values and preset of the first clipboard MOP to `targets` (only properties each target type has).</summary>
    public static bool PasteFormat(Workspace ws, string text, IEnumerable<Mop> targets)
    {
        var source = ParseMops(text).FirstOrDefault();
        var list = targets.ToList();
        if (source is null || list.Count == 0) return false;
        var old = list.Select(m => (m.Properties, m.Preset)).ToList();
        ws.Do("Paste format", () =>
        {
            foreach (var m in list)
            {
                var names = MopSchema.For(m.Type).Select(d => d.Name).ToHashSet();
                var copy = new PropertySet();
                foreach (var (name, slot) in source.Properties.Slots.Where(s => names.Contains(s.Key))) copy.Put(name, slot);
                m.Properties = copy;
                m.Preset = source.Preset;
            }
        }, () =>
        {
            for (var i = 0; i < list.Count; i++) (list[i].Properties, list[i].Preset) = old[i];
        });
        return true;
    }
}
