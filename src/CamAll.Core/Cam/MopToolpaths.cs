// WHAT: Single entry point that creates the toolpath of a MOP with the generator of its type.
// HOW: Plain dispatch on MopType; each generator reads everything it needs from the MopContext.
using CamAll.Core.Model;

namespace CamAll.Core.Cam;

public static class MopToolpaths
{
    public static Toolpath Generate(Drawing drawing, MopContext ctx, ToolLibrary? tools) => ctx.Mop.Type switch
    {
        MopType.Profile => ProfileGenerator.Generate(drawing, ctx, tools),
        MopType.Pocket => PocketGenerator.Generate(drawing, ctx, tools),
        MopType.Drill => DrillGenerator.Generate(drawing, ctx, tools),
        MopType.Engrave => EngraveGenerator.Generate(drawing, ctx, tools),
        MopType.VCarve => VCarveGenerator.Generate(drawing, ctx, tools),
        MopType.Profile3D => Profile3DGenerator.Generate(drawing, ctx, tools),
        MopType.NcFile => NcFileGenerator.Generate(ctx),
        MopType.Lathe => LatheGenerator.Generate(drawing, ctx),
        _ => throw new ArgumentOutOfRangeException(nameof(ctx)),
    };
}
