// WHAT: Toolpath of the NC File MOP (cam-ncfile-backplot.md): the moves of the source gcode file for
// display, and the file text itself for the gcode output.
// HOW: The file is read at every generation, so edits show up without re-opening. A missing file is an
// "Error:" warning, which makes the producer skip the MOP.
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public static class NcFileGenerator
{
    public static Toolpath Generate(MopContext ctx)
    {
        var file = ctx.GetString(MopProp.SourceFile);
        if (file == "" || !File.Exists(file))
            return new Toolpath { Warnings = { $"Error: {ctx.Mop.Name}: source file '{file}' was not found." } };
        var text = File.ReadAllText(file);
        var path = NcInterpreter.Parse(text, ctx.GetEnum<NcDistanceMode>(MopProp.DistanceMode), ctx.GetEnum<NcArcCenterMode>(MopProp.ArcCenterMode));
        path.VerbatimText = text;
        return path;
    }
}
