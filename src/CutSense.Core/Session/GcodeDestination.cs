// WHAT: Decides where Produce Gcode writes (gcode-output.md, config-system.md Out File Prompt): the
// stored Out File of the scope, or a suggested name when the user must be asked, and the folder the
// save dialog starts in.
// HOW: The Out File of a Part (or of the Part of a single MOP) wins over the Machining one; a relative
// path is taken relative to the drawing's folder. Out File Prompt IfExists asks only when the file
// exists, Always always asks, Never overwrites; with no Out File at all the user is always asked.
// Dialog folder order: Part Out File folder, Machining Out File folder, drawing folder, last browsed
// folder; folders that do not exist are skipped.
using CutSense.Core.Model;
using CutSense.Core.Post;

namespace CutSense.Core.Session;

public sealed record GcodeTarget(string? Path, bool Ask, string SuggestedName, string? StartFolder);

public static class GcodeDestination
{
    public static GcodeTarget Resolve(Workspace ws, Options options, Part? part, Mop? mop, string? lastFolder)
    {
        var drawing = ws.Drawing;
        var scopePart = part ?? (mop is null ? null : drawing.Machining.Parts.FirstOrDefault(p => p.Mops.Contains(mop)));
        var drawingFolder = ws.FilePath is null ? null : System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(ws.FilePath));
        var partFile = scopePart is { OutFile.Length: > 0 } ? Absolute(scopePart.OutFile, drawingFolder) : null;
        var machiningFile = drawing.Machining.OutFile.Length > 0 ? Absolute(drawing.Machining.OutFile, drawingFolder) : null;
        // A MOP or Part run without an Out File of its own gets the suggested name, never the whole-drawing file.
        var stored = part is null && mop is null ? machiningFile : partFile;
        var name = GcodeProducer.SuggestedName(drawing, options.DefaultGcodeExtension, part, mop);
        var folder = new[]
        {
            partFile is null ? null : System.IO.Path.GetDirectoryName(partFile),
            machiningFile is null ? null : System.IO.Path.GetDirectoryName(machiningFile),
            drawingFolder,
            lastFolder,
        }.FirstOrDefault(f => f is not null && Directory.Exists(f));
        var ask = stored is null || options.OutFilePrompt == OutFilePrompt.Always
            || options.OutFilePrompt == OutFilePrompt.IfExists && File.Exists(stored);
        return new GcodeTarget(stored, ask, name, folder);
    }

    private static string Absolute(string file, string? baseFolder) =>
        System.IO.Path.IsPathRooted(file) || baseFolder is null ? file : System.IO.Path.Combine(baseFolder, file);
}
