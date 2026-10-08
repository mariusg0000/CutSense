// WHAT: Loads post processor definitions from the `post` folder of the system folder: one `.campp`
// file per post, named by the file name without extension (gcode-postprocessor.md, Management).
// HOW: Files are read in ordinal name order so the result is deterministic.
namespace CutSense.Core.Post;

public static class PostFiles
{
    public const string Extension = ".campp";

    public static List<PostDefinition> LoadAll(string folder) =>
        !Directory.Exists(folder)
            ? new List<PostDefinition>()
            : Directory.GetFiles(folder, "*" + Extension).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => PostDefinition.Parse(Path.GetFileNameWithoutExtension(f), File.ReadAllText(f))).ToList();

    /// <summary>Writes the shipped posts into `folder` unless a file of that name exists.</summary>
    public static void InstallShipped(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var post in DefaultPosts.Shipped())
        {
            var path = Path.Combine(folder, post.Name + Extension);
            if (!File.Exists(path)) File.WriteAllText(path, post.Source);
        }
    }
}
