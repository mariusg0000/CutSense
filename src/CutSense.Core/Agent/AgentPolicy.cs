// WHAT: The properties an agent may not write (platform-agent-mcp.md, "Gcode exclusion"): the free
// text that reaches the gcode output or runs. The CAD and CAM tools reject a write to them as `blocked`.
// HOW: Matched by normalized property name (see NormalizePropertyName), unique across MOPs, presets and
// the machining folder; "Script" is the C# text of the drawing and its layers; "ToolChange" is the tool
// library's tool change text. PropertyNameAliases maps the few names get_object returns (the file format
// JSON) that differ from their grid row name even after normalization; keys and values are normalized
// on lookup, and a direct normalized match always wins over an alias.
using CutSense.Core.Model;

namespace CutSense.Core.Agent;

public static class AgentPolicy
{
    private static readonly HashSet<string> Blocked = new(new[]
    {
        "Script", "ToolChange", MopProp.CustomScript, MopProp.CustomMopHeader, MopProp.CustomMopFooter,
        nameof(Machining.CustomFileHeader), nameof(Machining.CustomFileFooter), nameof(Machining.PostProcessorMacros),
    }.Select(NormalizePropertyName), StringComparer.Ordinal);

    public static bool IsBlocked(string property) => Blocked.Contains(NormalizePropertyName(property));

    /// <summary>The one property-name normalization: case-insensitive, spaces, underscores and hyphens ignored.</summary>
    public static string NormalizePropertyName(string name) =>
        new(name.Where(c => c is not (' ' or '_' or '-')).Select(char.ToLowerInvariant).ToArray());

    /// <summary>Normalized get_object key -> grid row name, for keys that still differ after normalization.</summary>
    public static IReadOnlyDictionary<string, string> PropertyNameAliases { get; } = new Dictionary<string, string>
    {
        ["color"] = "Colour",
        ["origin"] = "Machining Origin",
        ["units"] = "Drawing Units",
        ["source"] = "Source File",
        ["sources"] = "Primitive IDs",
        ["sourcegroups"] = "Group IDs",
        ["toolnumber"] = "Tool",
    };
}

/// <summary>Thrown by a tool for a request the agent is not allowed to make; the result kind is `blocked`.</summary>
public sealed class BlockedException(string message) : Exception(message);
