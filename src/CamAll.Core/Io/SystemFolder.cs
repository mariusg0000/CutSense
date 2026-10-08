// WHAT: The system folder (config-system.md, "System folder and path macros"): the root that holds the
// style and tool libraries, post processors, templates and other shared content; creation on first
// start with the shipped content, and loading of the libraries a gcode run needs.
// HOW: The root accepts the macros {$user}, {$common} and {$home}. Shipped files are written only when
// missing, so edited copies are never overwritten. Libraries are read with the LibraryFiles/PostFiles loaders.
using CamAll.Core.Model;
using CamAll.Core.Post;

namespace CamAll.Core.Io;

public sealed class SystemFolder
{
    public static readonly string[] SubFolders = { "styles", "tools", "post", "templates", "samples", "scripts", "plugins", "materials", "machines" };

    public SystemFolder(string root) => Root = root;

    public string Root { get; }
    public string Styles => Path.Combine(Root, "styles");
    public string Tools => Path.Combine(Root, "tools");
    public string Post => Path.Combine(Root, "post");

    /// <summary>The proposed default path: {$user}/CamAll.</summary>
    public const string DefaultPath = "{$user}/CamAll";

    public static string Expand(string path, string? user = null, string? common = null, string? home = null) => path
        .Replace("{$user}", user ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
        .Replace("{$common}", common ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData))
        .Replace("{$home}", home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <summary>Creates the sub folders and the shipped libraries and posts that are missing.</summary>
    public void EnsureCreated()
    {
        foreach (var sub in SubFolders) Directory.CreateDirectory(Path.Combine(Root, sub));
        foreach (var lib in ShippedLibraries.Styles())
            if (!File.Exists(Path.Combine(Styles, lib.Name + LibraryFiles.StyleExtension))) LibraryFiles.Save(lib, Styles);
        foreach (var lib in ShippedLibraries.Tools())
            if (!File.Exists(Path.Combine(Tools, lib.Name + LibraryFiles.ToolExtension))) LibraryFiles.Save(lib, Tools);
        PostFiles.InstallShipped(Post);
    }

    public GcodeLibraries LoadLibraries() => new(
        LibraryFiles.LoadStyleLibraries(Styles), LibraryFiles.LoadToolLibraries(Tools), PostFiles.LoadAll(Post));
}

public static class ShippedLibraries
{
    /// <summary>The default styles hold the usual tool and depth values so a new MOP produces a toolpath at once.</summary>
    public static List<StyleLibrary> Styles()
    {
        StyleLibrary Make(string name, double tool, double target, double increment)
        {
            var lib = new StyleLibrary(name);
            var props = lib.DefaultStyle.Properties;
            props.SetValue(MopProp.ToolDiameter, tool);
            props.SetValue(MopProp.TargetDepth, target);
            props.SetValue(MopProp.DepthIncrement, increment);
            return lib;
        }
        return new() { Make("Standard-mm", 6, -1, 1), Make("Standard-in", 0.25, -0.04, 0.04) };
    }

    public static List<ToolLibrary> Tools()
    {
        var mm = new ToolLibrary("Default-mm");
        mm.Add(new Tool { Index = 1, Diameter = 3, Flutes = 2 });
        mm.Add(new Tool { Index = 2, Diameter = 6, Flutes = 2 });
        mm.Add(new Tool { Index = 3, Diameter = 3, Flutes = 2, Profile = ToolProfile.BallNose });
        mm.Add(new Tool { Index = 4, Diameter = 6, Profile = ToolProfile.VCutter, VeeAngle = 90 });
        mm.Add(new Tool { Index = 5, Diameter = 3, Profile = ToolProfile.Drill });
        var inch = new ToolLibrary("Default-in") { NameFormat = "{$diameter} in - {$profile} - z={$flutes}" };
        inch.Add(new Tool { Index = 1, Diameter = 0.125, Flutes = 2 });
        inch.Add(new Tool { Index = 2, Diameter = 0.25, Flutes = 2 });
        inch.Add(new Tool { Index = 3, Diameter = 0.125, Flutes = 2, Profile = ToolProfile.BallNose });
        inch.Add(new Tool { Index = 4, Diameter = 0.25, Profile = ToolProfile.VCutter, VeeAngle = 90 });
        inch.Add(new Tool { Index = 5, Diameter = 0.125, Profile = ToolProfile.Drill });
        return new List<ToolLibrary> { mm, inch };
    }
}
