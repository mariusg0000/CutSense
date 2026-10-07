// WHAT: Tests of the MOP base model (T6) derived from the acceptance criteria of
// cam-operations-common.md, cam-operations-2d.md (matrix), document-model.md (value states, cache).
// HOW: Style libraries are built in memory; property values are checked through MopContext.
using System.Text.Json.Nodes;
using CamAll.Core.Cam;
using CamAll.Core.Geometry;
using CamAll.Core.Io;
using CamAll.Core.Model;
using Xunit;

namespace CamAll.Tests;

public class MachiningTests
{
    private static MopContext Context(Drawing d, Mop mop, params StyleLibrary[] libs) =>
        new(d.Machining, d.Machining.PartOf(mop)!, mop, new StyleResolver(libs.Length > 0 ? libs : new[] { new StyleLibrary("Standard-mm") }));

    // ------------------------------------------------------------- depth levels

    [Fact]
    public void DepthLevels_IncrementAndFinalIncrement()
    {
        Assert.Equal(new[] { -2.0, -4, -6 }, DepthLevels.Compute(0, -6, 2, 0));
        Assert.Equal(new[] { -2.0, -4, -5.5, -6 }, DepthLevels.Compute(0, -6, 2, 0.5));
        Assert.Equal(new[] { -2.0, -4, -5 }, DepthLevels.Compute(0, -5, 2, 0));
        Assert.Equal(new[] { -2.0, -4, -4.5, -5 }, DepthLevels.Compute(0, -5, 2, 0.5));
        Assert.Equal(new[] { -6.0 }, DepthLevels.Compute(0, -6, 0, 0));
        Assert.Equal(new[] { -1.0 }, DepthLevels.Compute(0, -1, 3, 0));
        Assert.Equal(new[] { -1.0 }, DepthLevels.Compute(0, -1, 2, 1.5)); // final increment deeper than the cut
        Assert.Equal(new[] { 8.0, 6, 4 }, DepthLevels.Compute(10, 4, 2, 0));
    }

    [Fact]
    public void DepthLevels_TargetAboveSurfaceIsClampedWithWarning()
    {
        var warnings = new List<string>();
        Assert.Equal(new[] { 0.0 }, DepthLevels.Compute(0, 3, 1, 0, warnings));
        Assert.Single(warnings);
        var none = new List<string>();
        DepthLevels.Compute(0, -1, 1, 0, none);
        Assert.Empty(none);
    }

    [Fact]
    public void DepthLevels_NoFloatingPointDuplicates()
    {
        var levels = DepthLevels.Compute(0, -1, 0.1, 0);
        Assert.Equal(10, levels.Count);
        Assert.Equal(-1.0, levels[^1]);
        Assert.Equal(levels.Count, levels.Distinct().Count());
    }

    // ------------------------------------------------------------ document tree

    [Fact]
    public void NewDrawing_HasMachining_AddMopCreatesPartAutomatically()
    {
        var d = new Drawing();
        Assert.Empty(d.Machining.Parts);
        var circle = d.AddEntity(new CircleEntity { Diameter = 10 });
        var mop = d.Machining.AddMop(MopType.Profile, new[] { circle.Id });
        var part = Assert.Single(d.Machining.Parts);
        Assert.Same(part, d.Machining.PartOf(mop));
        Assert.Equal(new[] { 1 }, mop.PrimitiveIds);
        Assert.Equal("Profile1", mop.Name);
        Assert.Equal("Profile2", d.Machining.AddMop(MopType.Profile, new int[0]).Name);
        Assert.Single(d.Machining.Parts);
    }

    [Fact]
    public void DeletedSourceEntity_IsReportedAsMissing_ConvertedOneKeepsOldId()
    {
        var d = new Drawing();
        var circle = d.AddEntity(new CircleEntity());
        var other = d.AddEntity(new CircleEntity());
        var mop = d.Machining.AddMop(MopType.Pocket, new[] { circle.Id, other.Id });
        Assert.Empty(mop.MissingSources(d));
        d.RemoveEntity(circle);
        Assert.Equal(new[] { circle.Id }, mop.MissingSources(d));
    }

    // ------------------------------------------------------------------ matrix

    [Fact]
    public void Applicability_FollowsTheMatrix()
    {
        Assert.True(MopSchema.Applies(MopType.Profile, MopProp.CutWidth));
        Assert.False(MopSchema.Applies(MopType.Pocket, MopProp.CutWidth));
        Assert.False(MopSchema.Applies(MopType.Drill, MopProp.StepOver));
        Assert.True(MopSchema.Applies(MopType.VCarve, MopProp.StepoverFeedrate));
        Assert.False(MopSchema.Applies(MopType.VCarve, MopProp.StepOver));
        Assert.True(MopSchema.Applies(MopType.VCarve, MopProp.DepthIncrement));
        Assert.False(MopSchema.Applies(MopType.VCarve, MopProp.FinalDepthIncrement));
        Assert.False(MopSchema.Applies(MopType.VCarve, MopProp.MillingDirection));
        Assert.True(MopSchema.Applies(MopType.Engrave, MopProp.FinalDepthIncrement));
        Assert.True(MopSchema.Applies(MopType.Engrave, MopProp.RoughingClearance));
        Assert.True(MopSchema.Applies(MopType.Drill, MopProp.RoughingClearance));
        Assert.False(MopSchema.Applies(MopType.VCarve, MopProp.RoughingClearance));
        Assert.All(new[] { MopType.Profile, MopType.Pocket, MopType.Drill, MopType.Engrave, MopType.VCarve },
            t => Assert.True(MopSchema.Applies(t, MopProp.ToolDiameter) && MopSchema.Applies(t, MopProp.CustomMopFooter)));
    }

    // -------------------------------------------------------------- resolution

    [Fact]
    public void Resolve_ValueBeatsStyleBeatsSchemaDefault()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        var lib = new StyleLibrary("Standard-mm");
        lib.DefaultStyle.Properties.SetValue(MopProp.CutFeedrate, 800.0);
        var ctx = Context(d, mop, lib);

        Assert.Equal(800.0, ctx.GetDouble(MopProp.CutFeedrate));
        Assert.Equal("Default", ctx.ResolveWithSource(MopProp.CutFeedrate).Source.Split(':')[0]);
        Assert.Equal(200.0, ctx.GetDouble(MopProp.PlungeFeedrate)); // schema default
        mop.Properties.SetValue(MopProp.CutFeedrate, 150.0);
        Assert.Equal(150.0, ctx.GetDouble(MopProp.CutFeedrate));
        mop.Properties.SetDefault(MopProp.CutFeedrate);
        Assert.Equal(800.0, ctx.GetDouble(MopProp.CutFeedrate)); // Default follows the style again
    }

    [Fact]
    public void Resolve_StyleChainMopPartMachining()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Pocket, new int[0]);
        var part = d.Machining.Parts[0];
        var lib = new StyleLibrary("Standard-mm");
        lib.Add("P").Properties.SetValue(MopProp.DepthIncrement, 2.0);
        lib.Add("M").Properties.SetValue(MopProp.DepthIncrement, 3.0);
        part.Style = "P";
        d.Machining.Style = "M";
        var ctx = Context(d, mop, lib);
        Assert.Equal(2.0, ctx.GetDouble(MopProp.DepthIncrement)); // Part before Machining
        Assert.Equal("Part:P", ctx.ResolveWithSource(MopProp.DepthIncrement).Source);
        part.Style = "";
        Assert.Equal(3.0, ctx.GetDouble(MopProp.DepthIncrement));
    }

    [Fact]
    public void Auto_UsesPartStockElseMachiningStock()
    {
        var d = new Drawing();
        d.Machining.Stock = new Stock { Surface = 0, SizeX = 100, SizeY = 100, SizeZ = 10 };
        var mopA = d.Machining.AddMop(MopType.Profile, new int[0]);
        var partB = d.Machining.AddPart();
        var mopB = d.Machining.AddMop(MopType.Profile, new int[0]);
        partB.Stock = new Stock { Surface = 2, SizeX = 50, SizeY = 50, SizeZ = 4 };
        foreach (var m in new[] { mopA, mopB })
        {
            m.Properties.SetAuto(MopProp.StockSurface);
            m.Properties.SetAuto(MopProp.TargetDepth);
        }
        var a = Context(d, mopA);
        var b = Context(d, mopB);
        Assert.Equal((0.0, -10.0), (a.GetDouble(MopProp.StockSurface), a.GetDouble(MopProp.TargetDepth)));
        Assert.Equal((2.0, -2.0), (b.GetDouble(MopProp.StockSurface), b.GetDouble(MopProp.TargetDepth)));
    }

    [Fact]
    public void Auto_WithoutStockFallsBackToSchemaDefault()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        mop.Properties.SetAuto(MopProp.TargetDepth);
        Assert.Equal(0.0, Context(d, mop).GetDouble(MopProp.TargetDepth));
    }

    [Fact]
    public void ResetToDefaults_MakesEveryPropertyDefault()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        mop.Properties.SetValue(MopProp.CutFeedrate, 1.0);
        mop.Properties.SetAuto(MopProp.TargetDepth);
        mop.ResetToDefaults();
        Assert.All(MopSchema.For(MopType.Profile), def => Assert.Equal(PropState.Default, mop.Properties.Get(def.Name).State));
    }

    // ------------------------------------------------------------------- cache

    [Fact]
    public void Cache_StyleChangeAsksOncePerChangedProperty()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        var lib = new StyleLibrary("Standard-mm");
        lib.DefaultStyle.Properties.SetValue(MopProp.DepthIncrement, 2.0);
        var ctx = Context(d, mop, lib);
        Assert.True(ctx.UpdateCache(CacheConflictAction.Unspecified, _ => throw new Exception("asked on first fill")));
        Assert.Equal(2.0, mop.Properties.Get(MopProp.DepthIncrement).Cached);

        lib.DefaultStyle.Properties.SetValue(MopProp.DepthIncrement, 3.0);
        lib.DefaultStyle.Properties.SetValue(MopProp.CutFeedrate, 900.0);
        var asked = new List<string>();
        Assert.True(ctx.UpdateCache(CacheConflictAction.Unspecified, c => { asked.Add(c.Property); return ConflictChoice.UseNew; }));
        Assert.Equal(new[] { MopProp.CutFeedrate, MopProp.DepthIncrement }.Order(), asked.Order());
        Assert.Equal(3.0, mop.Properties.Get(MopProp.DepthIncrement).Cached);

        lib.DefaultStyle.Properties.SetValue(MopProp.DepthIncrement, 4.0);
        Assert.True(ctx.UpdateCache(CacheConflictAction.Unspecified, _ => ConflictChoice.UseExisting));
        Assert.Equal(PropState.Value, mop.Properties.Get(MopProp.DepthIncrement).State); // existing value kept as explicit
        Assert.Equal(3.0, ctx.GetDouble(MopProp.DepthIncrement));
    }

    [Fact]
    public void Cache_LetsADrawingWork_WhenTheStyleLibraryIsGone()
    {
        var d = new Drawing();
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        mop.Style = "Gone";
        mop.Properties.SetCached(MopProp.CutFeedrate, 777.0);
        var ctx = Context(d, mop); // no such style anywhere
        Assert.False(ctx.Styles.HasStyle("Gone"));
        Assert.Equal(777.0, mop.Properties.GetDouble(MopProp.CutFeedrate)); // the cached value is what a regeneration uses
    }

    // -------------------------------------------------------------------- tool

    [Fact]
    public void Tool_DiameterZeroTakesLibrary_NumberCascades()
    {
        var d = new Drawing();
        var lib = new ToolLibrary("Default-mm");
        lib.Add(new Tool { Index = 2, Diameter = 6, Profile = ToolProfile.BallNose });
        lib.Add(new Tool { Index = 5, Diameter = 3 });
        var mop = d.Machining.AddMop(MopType.Profile, new int[0]);
        var ctx = Context(d, mop);
        mop.Properties.SetValue(MopProp.ToolNumber, 2);
        var tool = ctx.ResolveTool(lib);
        Assert.Equal((6.0, ToolProfile.BallNose), (tool.Diameter, tool.Profile));
        mop.Properties.SetValue(MopProp.ToolDiameter, 4.0);
        Assert.Equal(4.0, ctx.ResolveTool(lib).Diameter);

        mop.Properties.SetValue(MopProp.ToolNumber, 0);
        Assert.Equal(0, ctx.ToolNumber); // no tool change
        d.Machining.ToolNumber = 5;
        Assert.Equal(5, ctx.ToolNumber);
        d.Machining.Parts[0].ToolNumber = 2;
        Assert.Equal(2, ctx.ToolNumber); // Part overrides Machining
        mop.Properties.SetValue(MopProp.ToolNumber, 5);
        Assert.Equal(5, ctx.ToolNumber); // MOP overrides both
        Assert.Equal("Default-mm", ctx.ToolLibraryName(Units.Mm));
        d.Machining.ToolLibrary = "Job";
        Assert.Equal("Job", ctx.ToolLibraryName(Units.Mm));
        d.Machining.Parts[0].ToolLibrary = "PartLib";
        Assert.Equal("PartLib", ctx.ToolLibraryName(Units.Inch));
    }

    // -------------------------------------------------------------------- file

    [Fact]
    public void File_MachiningRoundTripIsLosslessAndByteIdentical()
    {
        var d = new Drawing("M");
        var circle = d.AddEntity(new CircleEntity { Diameter = 10 });
        d.Machining.Stock = new Stock { Material = "Wood", SizeX = 100, SizeY = 80, SizeZ = 12, OffsetX = -10 };
        d.Machining.ToolLibrary = "Job";
        var part = d.Machining.AddPart("Front");
        part.MachiningOrigin = new Point3(5, 6, 0);
        part.Stock = new Stock { SizeZ = 3 };
        var mop = d.Machining.AddMop(MopType.VCarve, new[] { circle.Id });
        mop.Style = "Wood";
        mop.StartPoint = new Point3(1, 2, 0);
        mop.Enabled = false;
        mop.Properties.SetValue(MopProp.TargetDepth, -3.0);
        mop.Properties.SetAuto(MopProp.StockSurface);
        mop.Properties.SetCached(MopProp.CutFeedrate, 450.0);
        mop.Properties.SetValue(MopProp.CustomMopHeader, "( header )");
        d.Machining.AddPart("Back");
        d.Machining.ActivePart = part;

        var json = DrawingFile.ToJson(d);
        var loaded = DrawingFile.FromJson(json);
        Assert.Equal(json, DrawingFile.ToJson(loaded));
        Assert.Equal("Wood", loaded.Machining.Stock.Material);
        Assert.Equal(-10, loaded.Machining.Stock.OffsetX);
        Assert.Equal(2, loaded.Machining.Parts.Count);
        Assert.Same(loaded.Machining.Parts[0], loaded.Machining.ActivePart);
        var lp = loaded.Machining.Parts[0];
        Assert.Equal(new Point3(5, 6, 0), lp.MachiningOrigin);
        Assert.True(lp.Stock.IsDefined);
        Assert.Null(loaded.Machining.Parts[1].MachiningOrigin);
        var lm = Assert.Single(lp.Mops);
        Assert.Equal((MopType.VCarve, false, "Wood"), (lm.Type, lm.Enabled, lm.Style));
        Assert.Equal(new[] { circle.Id }, lm.PrimitiveIds);
        Assert.Equal(new Point3(1, 2, 0), lm.StartPoint);
        Assert.Equal(-3.0, lm.Properties.GetDouble(MopProp.TargetDepth));
        Assert.Equal(PropState.Auto, lm.Properties.Get(MopProp.StockSurface).State);
        Assert.Equal(450.0, lm.Properties.Get(MopProp.CutFeedrate).Cached);
        Assert.Equal("( header )", lm.Properties.GetString(MopProp.CustomMopHeader));
    }

    [Fact]
    public void File_UnknownMachiningPropertiesSurvive()
    {
        var d = new Drawing();
        d.Machining.AddMop(MopType.Pocket, new int[0]);
        var root = JsonNode.Parse(DrawingFile.ToJson(d))!.AsObject();
        root["machining"]!["future"] = 1;
        root["machining"]!["parts"]![0]!["futurePart"] = "p";
        root["machining"]!["parts"]![0]!["mops"]![0]!["futureMop"] = true;
        var again = JsonNode.Parse(DrawingFile.ToJson(DrawingFile.FromJson(root.ToJsonString())))!;
        Assert.Equal(1, (int)again["machining"]!["future"]!);
        Assert.Equal("p", (string)again["machining"]!["parts"]![0]!["futurePart"]!);
        Assert.True((bool)again["machining"]!["parts"]![0]!["mops"]![0]!["futureMop"]!);
    }
}
