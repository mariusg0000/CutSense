// WHAT: Tests of the UI translation lookup (ui-workspace.md, Localisation).
// HOW: Translation files are written to a temporary system folder; the lookup is static, so each test loads its own language.
using CutSense.Core.Session;

namespace CutSense.Tests;

public class TranslationsTests
{
    private static string Folder(string language, string json)
    {
        var dir = Path.Combine(Path.GetTempPath(), "cutsense-tr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, Translations.FolderName));
        File.WriteAllText(Path.Combine(dir, Translations.FolderName, language + ".json"), json);
        return dir;
    }

    [Fact]
    public void TranslatesKnownKeysAndFallsBackToEnglish()
    {
        Assert.Null(Translations.Load(Folder("Test", "{\"Save\":\"Salveaza\"}"), "Test"));
        Assert.Equal("Salveaza", Translations.T("Save"));
        Assert.Equal("Open...", Translations.T("Open..."));
        Translations.Load("", "English");
    }

    [Fact]
    public void MissingOrCorruptFileReportsAndKeepsEnglish()
    {
        Assert.NotNull(Translations.Load(Folder("Test", "{"), "Test"));
        Assert.Equal("Save", Translations.T("Save"));
        Assert.NotNull(Translations.Load(Folder("Test", "{}"), "Other"));
        Assert.Equal("Save", Translations.T("Save"));
        Translations.Load("", "English");
    }
}
