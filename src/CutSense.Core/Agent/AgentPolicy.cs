// WHAT: The properties an agent may not write (platform-agent-mcp.md, "Gcode exclusion"): the free
// text that reaches the gcode output or runs. The CAD and CAM tools reject a write to them as `blocked`.
// HOW: Matched by property name (spaces ignored), unique across MOPs, presets and the machining folder; "Script" is the C# text of the drawing and its layers; "ToolChange" is the tool library's tool change text.
using CutSense.Core.Model;

namespace CutSense.Core.Agent;

public static class AgentPolicy
{
    private static readonly HashSet<string> Blocked = new(StringComparer.OrdinalIgnoreCase)
    {
        "Script", "ToolChange", MopProp.CustomScript, MopProp.CustomMopHeader, MopProp.CustomMopFooter,
        nameof(Machining.CustomFileHeader), nameof(Machining.CustomFileFooter), nameof(Machining.PostProcessorMacros),
    };

    public static bool IsBlocked(string property) => Blocked.Contains(property);
}

/// <summary>Thrown by a tool for a request the agent is not allowed to make; the result kind is `blocked`.</summary>
public sealed class BlockedException(string message) : Exception(message);
