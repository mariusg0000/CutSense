// WHAT: Tests of presets, preset resolution, the property cache, and tool libraries (T5) derived
// from the acceptance criteria of cam-parameters-presets.md and document-model.md.
// HOW: Property names are free strings here; the MOP property schema comes with T6.
using CutSense.Core.Io;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class LibraryTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cutsense-lib").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private static PresetLibrary Library()
    {
        var lib = new PresetLibrary("Standard-mm");
        lib.Add("Wood").Properties.SetValue("DepthIncrement", 2.0);
        lib.Find("Wood")!.Properties.SetValue("CutFeedrate", 800.0);
        return lib;
    }

    [Fact]
    public void Preset_NeedsAUniqueName_AndRenames()
    {
        var lib = Library();
        Assert.Throws<ArgumentException>(() => lib.Add(""));
        Assert.Throws<ArgumentException>(() => lib.Add("Wood"));
        var other = lib.Add("Brass");
        lib.Rename(other, "Alu");
        Assert.Equal("Alu", other.Name);
        Assert.Throws<ArgumentException>(() => lib.Rename(other, "Wood"));
        lib.Remove(other);
        Assert.Null(lib.Find("Alu"));
    }

    [Fact]
    public void PresetResolver_FindsAcrossLibraries_FirstLibraryWins()
    {
        var wood = new PresetLibrary("Wood-mm");
        wood.Add("S").Properties.SetValue("CutFeedrate", 1.0);
        var std = new PresetLibrary("Standard-mm");
        std.Add("S").Properties.SetValue("CutFeedrate", 2.0);
        std.Add("T").Properties.SetValue("CutFeedrate", 3.0);
        var r = new PresetResolver(new[] { wood, std });
        Assert.Equal(1.0, r.Value("S", "CutFeedrate"));
        Assert.Equal(3.0, r.Value("T", "CutFeedrate"));
        Assert.Null(r.Value("S", "Unknown"));
    }

    [Fact]
    public void MissingPreset_IsFlagged_AndCachedValuesStay()
    {
        var props = new PropertySet();
        props.SetCached("CutFeedrate", 250.0);
        var without = new PresetResolver(new[] { new PresetLibrary("Other") });
        Assert.False(without.Has("S"));
        Assert.True(without.Has(""));
        Assert.Null(without.Value("S", "CutFeedrate"));
        Assert.Equal(250.0, props.GetDouble("CutFeedrate"));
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
        Assert.Equal(("DepthIncrement", "Wood", 2.0, 3.0), (seen!.Property, seen.Source, seen.Cached, seen.Fresh));
        Assert.Equal(PropState.Inherit, props.Get("DepthIncrement").State);
        Assert.Equal(3.0, props.GetDouble("DepthIncrement"));

        props = Fresh();
        Assert.True(PropertyCache.Update(props, "DepthIncrement", 3.0, "Wood", CacheConflictAction.Unspecified, _ => ConflictChoice.UseExisting));
        Assert.Equal(PropState.Value, props.Get("DepthIncrement").State); // becomes explicit
        Assert.Equal(2.0, props.GetDouble("DepthIncrement"));

        props = Fresh();
        Assert.False(PropertyCache.Update(props, "DepthIncrement", 3.0, "Wood", CacheConflictAction.Unspecified, _ => ConflictChoice.Cancel));
        Assert.Equal(PropState.Inherit, props.Get("DepthIncrement").State);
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
    public void ToolLookup_TakesDiameterProfileAndAngleFromTheLibraryEntry()
    {
        var lib = Tools();
        var fromLib = ToolLookup.Resolve(lib, 3);
        Assert.Equal(6, fromLib.Diameter);
        Assert.Equal(ToolProfile.EndMill, fromLib.Profile);
        Assert.Equal(60, ToolLookup.Resolve(lib, 4).Entry!.VeeAngle);
    }

    [Fact]
    public void ToolLookup_NoEntryOrNumberZeroOrNoLibrary_HasNoTool()
    {
        var lib = Tools();
        var missing = ToolLookup.Resolve(lib, 9);
        Assert.Equal(0, missing.Diameter);
        Assert.Null(missing.Entry);
        Assert.Null(ToolLookup.Resolve(lib, 0).Entry);
        Assert.Equal(0, ToolLookup.Resolve(null, 3).Diameter);
    }

    [Fact]
    public void ToolFilter_VCarveTakesVCuttersLatheTakesLatheToolsOthersAllButLathe()
    {
        var lib = TestTools.Standard();
        Assert.Equal(new[] { 2, 3 }, lib.Tools.Where(t => ToolFilter.Matches(MopType.VCarve, t)).Select(t => t.Index));
        Assert.Equal(new[] { 5 }, lib.Tools.Where(t => ToolFilter.Matches(MopType.Lathe, t)).Select(t => t.Index));
        Assert.Equal(new[] { 1, 2, 3, 4 }, lib.Tools.Where(t => ToolFilter.Matches(MopType.Profile, t)).Select(t => t.Index));
        Assert.Equal(2, ToolFilter.First(MopType.VCarve, lib)!.Index);
        Assert.Null(ToolFilter.First(MopType.Lathe, new ToolLibrary("Empty")));
    }

    [Fact]
    public void MissingTool_GivesAnErrorAndNoToolpath()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        var ctx = new MopContext(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));
        var none = CutSense.Core.Cam.MopToolpaths.Generate(d, ctx, TestTools.Standard());
        Assert.Empty(none.Moves);
        Assert.Contains(none.Warnings, w => w.Contains("Error: choose a tool from the library"));
        mop.Properties.SetValue(MopProp.ToolNumber, 9.0);
        Assert.Contains(CutSense.Core.Cam.MopToolpaths.Generate(d, ctx, TestTools.Standard()).Warnings, w => w.Contains("tool T9 is not in library 'Default-mm'"));
    }

    [Fact]
    public void NewMop_TakesTheFirstMatchingToolOfTheLibrary()
    {
        var ws = new CutSense.Core.Session.Workspace();
        ws.New(Units.Mm);
        var vee = ws.AddMop(MopType.VCarve, new Entity[0]);
        var profile = ws.AddMop(MopType.Profile, new Entity[0]);
        Assert.Equal(4, Convert.ToInt32(vee.Properties.Get(MopProp.ToolNumber).Value));
        Assert.Equal(1, Convert.ToInt32(profile.Properties.Get(MopProp.ToolNumber).Value));
    }

    [Fact]
    public void LibraryNameDefaults()
    {
        Assert.Equal("M", ToolLookup.LibraryName("M", Units.Mm));
        Assert.Equal("Default-mm", ToolLookup.LibraryName("", Units.Mm));
        Assert.Equal("Default-in", ToolLookup.LibraryName("", Units.Inch));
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
    public void PresetLibrary_SaveLoadIsLosslessDeterministicAndBacksUp()
    {
        var lib = Library();
        var s = lib.Add("Brass");
        s.Properties.SetValue("Name", "x\ty");
        s.Properties.SetValue("Flag", true);
        s.Properties.SetCached("CutFeedrate", 120.5);
        LibraryFiles.Save(lib, _dir);
        var path = Path.Combine(_dir, "Standard-mm.campresets");
        var first = File.ReadAllBytes(path);

        var loaded = Assert.Single(LibraryFiles.LoadPresetLibraries(_dir));
        Assert.Equal("Standard-mm", loaded.Name);
        Assert.Equal(2.0, loaded.Find("Wood")!.Properties.GetDouble("DepthIncrement"));
        Assert.Equal("x\ty", loaded.Find("Brass")!.Properties.GetString("Name"));
        Assert.True(loaded.Find("Brass")!.Properties.GetBool("Flag"));
        Assert.Equal(120.5, loaded.Find("Brass")!.Properties.Get("CutFeedrate").Cached);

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
        Assert.Throws<FileFormatException>(() => LibraryFiles.PresetsFromJson("X", "{\"formatVersion\":\"2.0\"}"));
        Assert.Throws<FileFormatException>(() => LibraryFiles.ToolsFromJson("X", "garbage"));
    }
}
