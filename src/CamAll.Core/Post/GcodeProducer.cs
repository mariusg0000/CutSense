// WHAT: Produce Gcode (gcode-output.md): generates the toolpaths of the enabled MOPs of a drawing, a
// Part or a single MOP and posts them with the post processor the Machining names; also the naming and
// writing of the output file.
// HOW: MOPs are walked in tree order. A MOP whose generation reports an error (message starting with
// "Error:") is skipped and reported; other warnings are collected and the output is produced anyway.
// Styles and tools come from the given libraries exactly as in the interactive generation.
using CamAll.Core.Cam;
using CamAll.Core.Io;
using CamAll.Core.Model;

namespace CamAll.Core.Post;

/// <summary>The libraries a production run needs; the default post is used when the Machining names none.</summary>
public sealed record GcodeLibraries(IReadOnlyList<StyleLibrary> Styles, IReadOnlyList<ToolLibrary> Tools,
    IReadOnlyList<PostDefinition> Posts, string DefaultPost = DefaultPosts.DefaultName)
{
    public PostDefinition FindPost(string name) =>
        Posts.FirstOrDefault(p => p.Name == name) ?? Posts.FirstOrDefault(p => p.Name == DefaultPost) ?? Posts.First();
}

public static class GcodeProducer
{
    /// <summary>Gcode of all enabled MOPs, of the enabled MOPs of `part`, or of `mop` alone.</summary>
    public static PostResult Produce(Drawing drawing, GcodeLibraries libraries, DateTime now, Part? part = null, Mop? mop = null)
    {
        var machining = drawing.Machining;
        var warnings = new List<string>();
        var jobs = new List<MopJob>();
        foreach (var p in machining.Parts.Where(p => part is null ? p.Enabled : p == part))
        {
            var first = jobs.Count;
            foreach (var m in p.Mops.Where(m => mop is null ? m.Enabled : m == mop))
            {
                var styles = ResolveStyles(drawing, p, libraries);
                var ctx = new MopContext(machining, p, m, styles);
                var tools = libraries.Tools.FirstOrDefault(t => t.Name == ctx.ToolLibraryName(drawing.Units));
                var path = MopToolpaths.Generate(drawing, ctx, tools);
                warnings.AddRange(path.Warnings);
                if (path.Warnings.Any(w => w.StartsWith("Error:", StringComparison.Ordinal)))
                {
                    warnings.Add($"{m.Name}: skipped because of an error.");
                    continue;
                }
                jobs.Add(new MopJob(p, m, ctx, path, ctx.ToolNumber, ctx.ResolveTool(tools)));
            }
            if (mop is null && p.Nesting.Method != NestMethod.None) Nest(drawing, p, jobs, first);
        }
        var result = GcodePost.Produce(drawing, libraries.FindPost(machining.PostProcessor), jobs, now);
        warnings.AddRange(result.Warnings);
        return result with { Warnings = warnings };
    }

    /// <summary>Replaces the jobs of `part` from index `first` by their copies at the nest positions.</summary>
    private static void Nest(Drawing drawing, Part part, List<MopJob> jobs, int first)
    {
        var own = jobs.GetRange(first, jobs.Count - first);
        var offsets = NestPlacement.Offsets(part.Nesting, drawing, NestPlacement.Extent(own.Select(j => j.Path)));
        jobs.RemoveRange(first, own.Count);
        jobs.AddRange(NestPlacement.Expand(own, offsets, part.Nesting.GcodeOrder));
    }

    public static StyleResolver ResolveStyles(Drawing drawing, Part part, GcodeLibraries libraries)
    {
        var stock = part.Stock.IsDefined ? part.Stock : drawing.Machining.Stock;
        var named = part.StyleLibrary != "" ? part.StyleLibrary : drawing.Machining.StyleLibrary;
        var found = LibrarySearch.Names(named, stock.Material, drawing.Units)
            .Select(n => libraries.Styles.FirstOrDefault(l => l.Name == n)).OfType<StyleLibrary>().ToList();
        return new StyleResolver(found);
    }

    /// <summary>
    /// Suggested output file name without folder: the drawing name, then the Part and MOP names for
    /// those scopes, then the extension (gcode-output.md, Produce Gcode).
    /// </summary>
    public static string SuggestedName(Drawing drawing, string extension, Part? part = null, Mop? mop = null)
    {
        var name = drawing.Name == "" ? "Untitled" : drawing.Name;
        if (part is not null) name += "." + part.Name;
        if (mop is not null) name += "." + mop.Name;
        return name + extension;
    }

    /// <summary>Writes the gcode to `path`, keeping `backups` older versions.</summary>
    public static void Write(string path, string gcode, int backups = 2)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, gcode, new System.Text.UTF8Encoding(false));
        Backups.Rotate(path, backups);
        File.Move(temp, path, overwrite: true);
    }
}
