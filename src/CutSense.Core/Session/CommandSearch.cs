// WHAT: Command search ranking (ui-workspace.md, Command search): filters the command catalogue by a
// typed query and orders the matches; an empty query lists the most recently run commands.
// HOW: Pure function over plain entries so the UI only renders the result. Case-insensitive; a title
// match beats a path (workspace/group) match, and within a title match the order is title prefix,
// word prefix, substring. Ties keep catalogue order.
namespace CutSense.Core.Session;

public sealed record CommandEntry(string Id, string Title, string Path, string? Shortcut, bool Enabled);

public static class CommandSearch
{
    public const int RecentCount = 5;

    /// <summary>`recent` lists command ids, most recent first.</summary>
    public static List<CommandEntry> Find(IReadOnlyList<CommandEntry> all, string query, IReadOnlyList<string> recent)
    {
        query = query.Trim();
        if (query.Length == 0)
            return recent.Select(id => all.FirstOrDefault(c => c.Id == id)).OfType<CommandEntry>().Take(RecentCount).ToList();
        return all.Select((c, i) => (Entry: c, Rank: Rank(c, query), Index: i))
            .Where(x => x.Rank < int.MaxValue)
            .OrderBy(x => x.Rank).ThenBy(x => x.Index)
            .Select(x => x.Entry).ToList();
    }

    private static int Rank(CommandEntry c, string query)
    {
        if (c.Title.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 0;
        var words = c.Title.Split(' ', '-', '/', '.');
        if (words.Any(w => w.StartsWith(query, StringComparison.OrdinalIgnoreCase))) return 1;
        if (c.Title.Contains(query, StringComparison.OrdinalIgnoreCase)) return 2;
        if (c.Path.Contains(query, StringComparison.OrdinalIgnoreCase)) return 3;
        return int.MaxValue;
    }
}
