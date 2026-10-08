// WHAT: The gcode result shown, simulated and exported in the Preview & Export stage.
// HOW: Produced in memory from the current document; it is current while the document's ContentRevision is
// unchanged (display toggles do not make it stale). Session state only, never saved with the drawing.
using CutSense.Core.Post;

namespace CutSense.Core.Session;

public sealed record GcodePreview(PostResult Result, int ContentRevision)
{
    public static GcodePreview Produce(Workspace ws) => new(ws.ProduceGcode(), ws.ContentRevision);

    public bool IsCurrent(Workspace ws) => ContentRevision == ws.ContentRevision;
}
