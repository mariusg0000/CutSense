// WHAT: The read-only `describe` agent tool (MCP discovery): property names, kinds, units, allowed
// values, defaults and help for an object (by ref), for a creatable entity type, or for a creatable MOP
// type, so an agent need not learn them by trial and error. With no parameter it lists the entity and
// MOP types that can be described.
// HOW: Rows come from the same builders set_properties uses (PropertyRows.For, LibraryRows.For for
// library objects, resolved through CadTools.Node), so every returned writable name is one
// set_properties accepts. MOP schema rows are resolved through the same MopContext and origin
// rendering as get_object full detail (ReadTools.Origin). The entity-type example is the file-format
// JSON of a default instance (DrawingFile.EntityFromJson/EntityToJson) usable unchanged in
// create_entities; the MOP-type rows reuse PropertyRows.MopRows on an unattached MOP with an
// explicitly passed part, so no document collection is touched and the document, its revision and the
// undo stack are untouched.
using System.Text.Json.Nodes;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.Core.Agent;

public static class DescribeTool
{
    // WHAT: The entity types DrawingFile.EntityFromJson accepts, Script excluded (the types
    // create_entities accepts); also the entity_type enum of the tool schema.
    internal static readonly string[] CreatableEntityTypes =
        { "Line", "Point list", "Surface", "Polyline", "Circle", "Arc", "Rectangle", "Text", "Region", "Spline", "Bitmap" };

    public static void Register(AgentSession session)
    {
        session.Register(ReadTools.Read("describe",
            "Describes property names, kinds, units, allowed values, defaults and help for an object (ref), a creatable entity type (entity_type) or a creatable MOP type (mop_type), so writes need no trial and error. " +
            "With ref returns {ref, properties}; with entity_type the file-format example usable unchanged in create_entities (example, fields) plus its writable properties; with mop_type its applicable properties with schema defaults; with no parameter {entity_types, mop_types}. At most one parameter.",
            ReadTools.Schema(
                ReadTools.P("ref", "string", "Object reference as in get_object/set_properties: entity:N, layer:N, group:N, part:N, mop:N, machining, document, tool_library:Name, tool:Lib/Index, preset_library:Name or preset:Lib/Name."),
                ReadTools.P("entity_type", "string", "Creatable entity type; returns a default example for create_entities and its writable properties.", CreatableEntityTypes),
                ReadTools.P("mop_type", "string", "Creatable MOP type; returns its applicable properties with schema defaults.", CamTools.CreatableMopTypes)),
            Describe, "Describe properties"));
    }

    private static JsonObject Describe(Workspace ws, JsonObject args)
    {
        var reference = Str(args, "ref");
        var entityType = Str(args, "entity_type");
        var mopType = Str(args, "mop_type");
        if (new[] { reference, entityType, mopType }.Count(v => v is not null) > 1)
            throw new ArgumentException("Give at most one of ref, entity_type and mop_type.");
        if (reference is not null) return DescribeRef(ws, reference);
        if (entityType is not null) return DescribeEntityType(ws, entityType);
        if (mopType is not null) return DescribeMopType(ws, mopType);
        return new JsonObject
        {
            ["entity_types"] = new JsonArray(CreatableEntityTypes.Select(t => (JsonNode)t).ToArray()),
            ["mop_types"] = new JsonArray(CamTools.CreatableMopTypes.Select(t => (JsonNode)t).ToArray()),
        };
    }

    // ------------------------------------------------------------------ by ref

    private static JsonObject DescribeRef(Workspace ws, string reference)
    {
        var node = CadTools.Node(ws, reference);
        var rows = node is PresetLibrary or ToolLibrary or Preset or Tool ? LibraryRows.For(ws, node) : PropertyRows.For(ws, node);
        MopContext? ctx = null;
        Dictionary<string, PropDef>? defsByRowName = null;
        if (node is Mop mop)
        {
            ctx = ws.ContextFor(ws.Drawing.Machining.PartOf(mop)!, mop);
            defsByRowName = MopSchema.For(mop.Type).ToDictionary(d => PropertyRows.MopRowLabel(d.Name));
        }
        var props = new JsonArray();
        foreach (var row in rows)
        {
            var o = new JsonObject
            {
                ["name"] = row.Name,
                ["category"] = row.Category,
                ["kind"] = row.Kind.ToString().ToLowerInvariant(),
            };
            if (row.Unit.Length > 0) o["unit"] = row.Unit;
            if (row.Choices.Count > 0) o["choices"] = Choices(row.Choices);
            o["value"] = row.Get();
            o["read_only"] = row.IsReadonly;
            o["blocked"] = AgentPolicy.IsBlocked(row.Name);
            o["active"] = row.IsShown;
            if (row.Description.Length > 0) o["help"] = row.Description;
            if (row.IsOwn is not null)
            {
                o["own"] = row.IsOwn();
                o["inherited"] = row.Placeholder is { } placeholder ? (JsonNode)placeholder() : null;
            }
            if (ctx is not null && defsByRowName!.TryGetValue(row.Name, out var def))
                o["origin"] = ReadTools.Origin(ctx.ResolveWithSource(def.Name).Source);
            props.Add(o);
        }
        return new JsonObject { ["ref"] = reference, ["properties"] = props };
    }

    // ------------------------------------------------------------------ by entity type

    private static JsonObject DescribeEntityType(Workspace ws, string entityType)
    {
        var canonical = CreatableEntityTypes.FirstOrDefault(t => string.Equals(t, entityType, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown entity_type '{entityType}'. Allowed entity types: {string.Join(", ", CreatableEntityTypes)}.");
        var entity = DrawingFile.EntityFromJson(new JsonObject { ["type"] = canonical });
        var example = (JsonObject)DrawingFile.EntityToJson(entity);
        example.Remove("id");
        if (example["tag"]?.GetValue<string>() is { Length: 0 }) example.Remove("tag");
        var props = new JsonArray();
        foreach (var row in PropertyRows.For(ws, entity).Where(r => !r.IsReadonly))
        {
            var o = new JsonObject { ["name"] = row.Name, ["kind"] = row.Kind.ToString().ToLowerInvariant() };
            if (row.Unit.Length > 0) o["unit"] = row.Unit;
            if (row.Choices.Count > 0) o["choices"] = Choices(row.Choices);
            if (row.Description.Length > 0) o["help"] = row.Description;
            props.Add(o);
        }
        return new JsonObject
        {
            ["entity_type"] = canonical,
            ["example"] = example,
            ["fields"] = new JsonArray(example.Select(p => (JsonNode)p.Key).ToArray()),
            ["properties"] = props,
        };
    }

    // ------------------------------------------------------------------ by MOP type

    private static JsonObject DescribeMopType(Workspace ws, string mopType)
    {
        if (!Enum.TryParse<MopType>(mopType, true, out var type))
            throw new ArgumentException($"Unknown mop_type '{mopType}'. Allowed MOP types: {string.Join(", ", CamTools.CreatableMopTypes)}.");
        if (type == MopType.NcFile)
            throw new ArgumentException($"MOP type 'NcFile' cannot be described. Allowed MOP types: {string.Join(", ", CamTools.CreatableMopTypes)}.");
        // Rows of an unattached MOP: MopRows needs a part for the schema rows but never adds the MOP to
        // it, so the document collections stay untouched.
        var mop = new Mop(type, "describe");
        var part = ws.Drawing.Machining.ActivePart ?? ws.Drawing.Machining.Parts.FirstOrDefault() ?? new Part("describe");
        var byLabel = PropertyRows.MopRows(ws, mop, part).GroupBy(r => r.Name).ToDictionary(g => g.Key, g => g.First());
        var props = new JsonArray();
        foreach (var def in MopSchema.For(type))
        {
            var row = byLabel[PropertyRows.MopRowLabel(def.Name)];
            var o = new JsonObject { ["name"] = def.Name, ["default"] = ReadTools.Value(def.Default) };
            o["kind"] = row.Kind.ToString().ToLowerInvariant();
            if (row.Unit.Length > 0) o["unit"] = row.Unit;
            if (row.Choices.Count > 0) o["choices"] = Choices(row.Choices);
            if (MopHelp.Text(def.Name) is { Length: > 0 } help) o["help"] = help;
            props.Add(o);
        }
        return new JsonObject { ["mop_type"] = type.ToString(), ["properties"] = props };
    }

    // ------------------------------------------------------------------ helpers

    private static JsonArray Choices(IEnumerable<string> choices) => new(choices.Select(c => (JsonNode)c).ToArray());

    private static string? Str(JsonObject args, string key) => args[key]?.GetValue<string>();
}
