// WHAT: The properties an agent may not write (platform-agent-mcp.md, "Gcode exclusion"): the free
// text that reaches the gcode output or runs. The CAD and CAM tools reject a write to them as `blocked`.
// HOW: Matched by property name, which is unique across MOPs, styles and the machining folder.
using CamAll.Core.Model;

namespace CamAll.Core.Agent;

public static class AgentPolicy
{
    private static readonly HashSet<string> Blocked = new(StringComparer.OrdinalIgnoreCase)
    {
        MopProp.CustomScript, MopProp.CustomMopHeader, MopProp.CustomMopFooter,
        nameof(Machining.CustomFileHeader), nameof(Machining.CustomFileFooter), nameof(Machining.PostProcessorMacros),
    };

    public static bool IsBlocked(string property) => Blocked.Contains(property);
}

/// <summary>Thrown by a tool for a request the agent is not allowed to make; the result kind is `blocked`.</summary>
public sealed class BlockedException(string message) : Exception(message);
