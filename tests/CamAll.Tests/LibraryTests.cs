// WHAT: Tests of styles, the resolution chain, the property cache, and tool libraries (T5) derived
// from the acceptance criteria of cam-styles-libraries.md and document-model.md.
// HOW: Property names are free strings here; the MOP property schema comes with T6.
using CamAll.Core.Io;
using CamAll.Core.Model;
using Xunit;

namespace CamAll.Tests;

public class LibraryTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("camall-lib").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private static StyleLibrary Library()
    {
        var lib = new StyleLibrary("Standard-mm");
        lib.DefaultStyle.Properties.SetValue("DepthIncrement", 2.0);
        lib.DefaultStyle.Properties.SetValue("CutFeedrate", 800.0);
        lib.DefaultStyle.Properties.SetAuto("TargetDepth");
        return lib;
    }

    [Fact]
    public void DefaultStyle_ExistsAndIsProtected()
    {
        var lib = new StyleLibrary("L");
        Assert.Equal("", lib.DefaultStyle.Name);
        Assert.Throws<InvalidOperationException>(() => lib.Remove(lib.DefaultStyle));
        Assert.Throws<InvalidOperationException>(() => lib.Rename(lib.DefaultStyle, "X"));
        Assert.Throws<ArgumentException>(() => lib.Add(""));
    }

    [Fact]
    public void ChildStyle_OnlyOverridesWhatItSets_ParentChangeFlowsDown()
    {
        var lib = Library();
        var parent = lib.Add("Wood");
        parent.Properties.SetValue("DepthIncrement", 3.0);
        var child = lib.AddVariant(parent, "Wood fast");
        child.Properties.SetValue("CutFeedrate", 1500.0);
        var r = new StyleResolver(new[] { lib });

        var feed = r.Resolve("CutFeedrate", "Wood fast", "", "");
        Assert.Equal(1500.0, feed.Value);
        Assert.Equal("Wood fast", feed.StyleName);
        var depth = r.Resolve("DepthIncrement", "Wood fast", "", "");
        Assert.Equal(3.0, depth.Value);
        Assert.Equal("Wood", depth.StyleName); // inherited from the parent, named exactly
        Assert.Equal("MOP", depth.Level);

        parent.Properties.SetValue("DepthIncrement", 4.0);
        Assert.Equal(4.0, r.Resolve("DepthIncrement", "Wood fast", "", "").Value);
    }

    [Fact]
    public void Chain_MopThenPartThenMachiningThenDefault()
    {
        var lib = Library();
        lib.Add("M").Properties.SetValue("CutFeedrate", 100.0);
        lib.Add("P").Properties.SetValue("CutFeedrate", 200.0);
        lib.Add("Q").Properties.SetValue("CutFeedrate", 300.0);
        var r = new StyleResolver(new[] { lib });

        Assert.Equal(200.0, r.Resolve("CutFeedrate", "", "P", "Q").Value); // blank MOP style: Part style
        Assert.Equal(100.0, r.Resolve("CutFeedrate", "M", "P", "Q").Value);
        Assert.Equal(300.0, r.Resolve("CutFeedrate", "", "", "Q").Value);
        var fromDefault = r.Resolve("CutFeedrate", "", "", "");
        Assert.Equal(800.0, fromDefault.Value);
        Assert.Equal("Default", fromDefault.Level);
        Assert.Equal("Part", r.Resolve("CutFeedrate", "", "P", "").Level);
    }

    [Fact]
    public void Chain_StyleLeavingPropertyDefaultFallsThroughToNextLevel()
    {
        var lib = Library();
        lib.Add("Empty");
        lib.Add("P").Properties.SetValue("CutFeedrate", 200.0);
        var r = new StyleResolver(new[] { lib });
        Assert.Equal(200.0, r.Resolve("CutFeedrate", "Empty", "P", "").Value);
        Assert.Equal(PropState.Auto, r.Resolve("TargetDepth", "Empty", "P", "").State);
        Assert.Equal(PropState.Default, r.Resolve("Unknown", "Empty", "P", "").State);
    }

    [Fact]
    public void MissingStyle_IsFlagged_AndCachedValuesStay()
    {
        var lib = Library();
        lib.Add("S").Properties.SetValue("CutFeedrate", 250.0);
        var props = new PropertySet();
        props.SetCached("CutFeedrate", 250.0);
        var without = new StyleResolver(new[] { new StyleLibrary("Other") });
        Assert.False(without.HasStyle("S"));
        Assert.True(without.HasStyle(""));
        Assert.Equal(250.0, props.GetDouble("CutFeedrate"));
    }

    [Fact]
    public void StyleInSeveralLibraries_ComesFromTheFirstInSearchOrder()
    {
        var wood = new StyleLibrary("Wood-mm");
        wood.Add("S").Properties.SetValue("CutFeedrate", 1.0);
        var std = new StyleLibrary("Standard-mm");
        std.Add("S").Properties.SetValue("CutFeedrate", 2.0);
        Assert.Equal(1.0, new StyleResolver(new[] { wood, std }).Resolve("CutFeedrate", "S", "", "").Value);
        Assert.Equal(2.0, new StyleResolver(new[] { std, wood }).Resolve("CutFeedrate", "S", "", "").Value);
    }

    [Fact]
    public void LibrarySearch_OrderAndMacros()
    {
        Assert.Equal(new[] { "Wood-mm", "Standard-mm" }, LibrarySearch.Names("", "Wood", Units.Mm));
        Assert.Equal(new[] { "Standard-in" }, LibrarySearch.Names("", "", Units.Inch));
        Assert.Equal(new[] { "Aluminium-in" }, LibrarySearch.Names("{$Material}-{$Units}", "Aluminium", Units.Inch));
        Assert.Equal(new[] { "Mine" }, LibrarySearch.Names("Mine", "Wood", Units.Mm));
    }

    [Fact]
    public void Rename_UpdatesChildParentLinks()
    {
        var lib = Library();
        var parent = lib.Add("A");
        var child = lib.AddVariant(parent, "B");
        lib.Rename(parent, "A2");
        Assert.Equal("A2", child.ParentName);
        Assert.Throws<ArgumentException>(() => lib.Rename(child, "A2"));
    }

    // ----------------------------------------------------------------- cache

    [Fact]
    public void Cache_FirstValueStoredWithoutAsking_ExplicitValueIgnored()
    {
        var props = new PropertySet();
        Assert.True(PropertyCache.Update(props, "DepthIncrement", 2.0, "S", CacheConflictAction.Unspecified, _ => throw new Exception("asked")));
        Assert.Equal(2.0, props.Get("DepthIncrement").Cached);
        props.SetValue("CutFeedrate", 500.0);
        Assert.True(PropertyCache.Update(props, "CutFeedrate", 900.0, "S", CacheConflictAction.Unspecified, _ => throw new Exception("asked")));
        Assert.Equal(500.0, props.GetDouble("CutFeedrate"));
    }

    [Fact]
    public void Cache_ConflictChoices()
    {
        PropertySet Fresh()
        {
            var p = new PropertySet();
            p.SetCached("DepthIncrement", 2.0);
            return p;
        }
        CacheConflict? seen = null;
        var props = Fresh();
        Assert.True(PropertyCache.Update(props, "DepthIncrement", 3.0, "Wood", CacheConflictAction.Unspecified,
            c => { seen = c; return ConflictChoice.UseNew; }));
        Assert.Equal(("DepthIncrement", "Wood", 2.0, 3.0), (seen!.Property, seen.StyleName, seen.Cached, seen.Fresh));
        Assert.Equal(PropState.Default, props.Get("DepthIncrement").State);
        Assert.Equal(3.0, props.GetDouble("DepthIncrement"));

        props = Fresh();
        Assert.True(PropertyCache.Update(props, "DepthIncrement", 3.0, "Wood", CacheConflictAction.Unspecified, _ => ConflictChoice.UseExisting));
        Assert.Equal(PropState.Value, props.Get("DepthIncrement").State); // becomes explicit
        Assert.Equal(2.0, props.GetDouble("DepthIncrement"));

        props = Fresh();
        Assert.False(PropertyCache.Update(props, "DepthIncrement", 3.0, "Wood", CacheConflictAction.Unspecified, _ => ConflictChoice.Cancel));
        Assert.Equal(PropState.Default, props.Get("DepthIncrement").State);
        Assert.Equal(2.0, props.GetDouble("DepthIncrement"));

        props = Fresh();
        Assert.True(PropertyCache.Update(props, "DepthIncrement", 3.0, "Wood", CacheConflictAction.UseNew, _ => throw new Exception("asked")));
        Assert.Equal(3.0, props.GetDouble("DepthIncrement"));
    }

    // ----------------------------------------------------------------- tools

    private static ToolLibrary Tools()
    {
        var lib = new ToolLibrary("Default-mm");
        lib.Add(new Tool { Index = 1, Diameter = 3, Flutes = 2 });
        lib.Add(new Tool { Index = 3, Diameter = 6, Flutes = 2 });
        lib.Add(new Tool { Index = 4, Diameter = 12, Profile = ToolProfile.VCutter, VeeAngle = 60 });
        return lib;
    }

    [Fact]
    public void ToolLookup_ExplicitValuesWinZeroTakesLibrary()
    {
        var lib = Tools();
        var fromLib = ToolLookup.Resolve(lib, 3, 0, ToolProfile.Unspecified);
        Assert.Equal(6, fromLib.Diameter);
        Assert.Equal(ToolProfile.EndMill, fromLib.Profile);
        Assert.Equal(4, ToolLookup.Resolve(lib, 3, 4, ToolProfile.Unspecified).Diameter);
        Assert.Equal(ToolProfile.BallNose, ToolLookup.Resolve(lib, 3, 0, ToolProfile.BallNose).Profile);
        Assert.Equal(60, ToolLookup.Resolve(lib, 4, 0, ToolProfile.Unspecified).Entry!.VeeAngle);
    }

    [Fact]
    public void ToolLookup_NoEntryOrNumberZero_NeedsMopValues()
    {
        var lib = Tools();
        var missing = ToolLookup.Resolve(lib, 9, 0, ToolProfile.Unspecified);
        Assert.Equal(0, missing.Diameter);
        Assert.Null(missing.Entry);
        Assert.Equal(5, ToolLookup.Resolve(lib, 9, 5, ToolProfile.EndMill).Diameter);
        Assert.Null(ToolLookup.Resolve(lib, 0, 0, ToolProfile.Unspecified).Entry);
        Assert.Equal(0, ToolLookup.Resolve(null, 3, 0, ToolProfile.Unspecified).Diameter);
    }

    [Fact]
    public void ToolNumberAndLibraryCascade()
    {
        Assert.Equal(7, ToolLookup.ToolNumber(7, 2, 1));
        Assert.Equal(2, ToolLookup.ToolNumber(0, 2, 1));
        Assert.Equal(1, ToolLookup.ToolNumber(0, 0, 1));
        Assert.Equal("P", ToolLookup.LibraryName("P", "M", Units.Mm));
        Assert.Equal("M", ToolLookup.LibraryName("", "M", Units.Mm));
        Assert.Equal("Default-in", ToolLookup.LibraryName("", "", Units.Inch));
    }

    [Fact]
    public void ToolNames_FormatRenameAllAndRenumber()
    {
        var lib = Tools();
        Assert.Equal("6 mm - End Mill - z=2", lib.Find(3)!.Name);
        lib.NameFormat = "T{$index} {$profile} {$diameter}/{$veeangle}";
        Assert.Equal("6 mm - End Mill - z=2", lib.Find(3)!.Name); // unchanged until Rename all
        lib.RenameAll();
        Assert.Equal("T3 End Mill 6/0", lib.Find(3)!.Name);
        Assert.Equal("T4 V-Cutter 12/60", lib.Find(4)!.Name);

        lib.Renumber(lib.Find(1)!, 3); // 3 is taken: 3 -> 4, 4 -> 5
        Assert.Equal(new[] { 3, 4, 5 }, lib.Tools.Select(t => t.Index));
        Assert.Equal(3, lib.Find(3)!.Diameter);
        Assert.Equal(12, lib.Find(5)!.Diameter);
        Assert.Throws<ArgumentException>(() => lib.Add(new Tool { Index = 3 }));
    }

    // ----------------------------------------------------------------- files

    [Fact]
    public void StyleLibrary_SaveLoadIsLosslessDeterministicAndBacksUp()
    {
        var lib = Library();
        var s = lib.Add("Wood");
        s.ParentName = "";
        s.Properties.SetValue("Name", "x\ty");
        s.Properties.SetValue("Flag", true);
        s.Properties.SetCached("CutFeedrate", 120.5);
        LibraryFiles.Save(lib, _dir);
        var path = Path.Combine(_dir, "Standard-mm.camstyles");
        var first = File.ReadAllBytes(path);

        var loaded = Assert.Single(LibraryFiles.LoadStyleLibraries(_dir));
        Assert.Equal("Standard-mm", loaded.Name);
        Assert.Equal(2.0, loaded.DefaultStyle.Properties.GetDouble("DepthIncrement"));
        Assert.Equal(PropState.Auto, loaded.DefaultStyle.Properties.Get("TargetDepth").State);
        Assert.Equal("x\ty", loaded.Find("Wood")!.Properties.GetString("Name"));
        Assert.True(loaded.Find("Wood")!.Properties.GetBool("Flag"));
        Assert.Equal(120.5, loaded.Find("Wood")!.Properties.Get("CutFeedrate").Cached);

        LibraryFiles.Save(loaded, _dir);
        Assert.Equal(first, File.ReadAllBytes(path));
        Assert.True(File.Exists(path + ".b1"));
    }

    [Fact]
    public void ToolLibrary_SaveLoad()
    {
        var lib = Tools();
        lib.Find(4)!.ToolChange = "M0 (change)";
        lib.Find(4)!.Comment = "V bit";
        LibraryFiles.Save(lib, _dir);
        var loaded = Assert.Single(LibraryFiles.LoadToolLibraries(_dir));
        Assert.Equal(3, loaded.Tools.Count);
        var v = loaded.Find(4)!;
        Assert.Equal((ToolProfile.VCutter, 60.0, "M0 (change)", "V bit"), (v.Profile, v.VeeAngle, v.ToolChange, v.Comment));
        Assert.Equal(lib.NameFormat, loaded.NameFormat);
        Assert.Equal(lib.Find(1)!.Name, loaded.Find(1)!.Name);
    }

    [Fact]
    public void NewerMajorVersion_IsRejected()
    {
        Assert.Throws<FileFormatException>(() => LibraryFiles.StylesFromJson("X", "{\"formatVersion\":\"2.0\"}"));
        Assert.Throws<FileFormatException>(() => LibraryFiles.ToolsFromJson("X", "garbage"));
    }
}
