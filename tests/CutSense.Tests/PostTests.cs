// WHAT: Tests of the post processor and gcode output (T13), derived from gcode-postprocessor.md and
// gcode-output.md (acceptance criteria) and acceptance-scenarios.md (scenario 1).
// HOW: Toolpaths are built by hand or by the generators; gcode is produced with the shipped posts or
// small posts parsed from text, and checked line by line.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Post;
using Xunit;

namespace CutSense.Tests;

public class PostTests
{
    private static readonly DateTime Now = new(2026, 10, 7, 12, 0, 0);

    private const string Minimal = """
        [Post File]
        {$header}
        {$mops}
        {$footer}
        [MOP]
        {$blocks}
        [Moves]
        Rapid={$_g0} {$_x} {$_y} {$_z}
        Feed Move={$_g1} {$_x} {$_y} {$_z} {$_f}
        Arc CW={$_g2} {$x} {$y} {$_z} {$i} {$j} {$_f}
        Arc CCW={$_g3} {$x} {$y} {$_z} {$i} {$j} {$_f}
        [Canned Cycles]
        Drill={$g81} {$_x} {$_y} {$_z} {$_r} {$_f}
        Drill Dwell={$g82} {$_x} {$_y} {$_z} {$_r} {$p} {$_f}
        Drill Peck={$g83} {$_x} {$_y} {$_z} {$_r} {$_q} {$_f}
        """;

    private static (Drawing Drawing, Mop Mop) Setup(MopType type = MopType.Profile)
    {
        var d = new Drawing("job");
        var mop = d.Machining.AddMop(type, Array.Empty<int>());
        mop.Properties.SetValue(MopProp.CutFeedrate, 100.0);
        mop.Properties.SetValue(MopProp.PlungeFeedrate, 50.0);
        mop.Properties.SetValue(MopProp.ClearancePlane, 5.0);
        return (d, mop);
    }

    private static MopContext Ctx(Drawing d, Mop mop) =>
        new(d.Machining, d.Machining.PartOf(mop)!, mop, new PresetResolver(new[] { new PresetLibrary("Standard-mm") }));

    private static MopJob Job(Drawing d, Mop mop, Toolpath path, int tool = 0)
    {
        var ctx = Ctx(d, mop);
        return new MopJob(d.Machining.PartOf(mop)!, mop, ctx, path, tool, ctx.ResolveTool(null));
    }

    private static string[] Lines(string gcode) => gcode.TrimEnd('\n').Split('\n');

    private static string[] Run(Drawing d, Mop mop, Toolpath path, string? post = null, int tool = 0)
    {
        var p = post is null ? PostDefinition.Parse("t", Minimal) : PostDefinition.Parse("t", post);
        return Lines(GcodePost.Produce(d, p, new[] { Job(d, mop, path, tool) }, Now).Text);
    }

    private static Toolpath Path(Action<PathWriter> build, double clearance = 5)
    {
        var path = new Toolpath();
        build(new PathWriter(path, clearance, 0));
        return path;
    }

    // ------------------------------------------------------------ number format

    [Theory]
    [InlineData("0.####", 1.5, "1.5")]
    [InlineData("0.####", 2.0, "2")]
    [InlineData("0.####", -0.00001, "0")]
    [InlineData("0.####", 0.12345, "0.1235")]
    [InlineData("0.00", 3.0, "3.00")]
    [InlineData("#.#0", 1.234, "1.23")]
    [InlineData("#.#0", 0.5, ".5")]
    [InlineData("#.#0", 0.0, ".0")]
    [InlineData("0000", 12.0, "0012")]
    public void NumberFormat_Patterns(string pattern, double value, string expected) =>
        Assert.Equal(expected, new NumberFormat(pattern).Format(value));

    [Fact]
    public void NumberFormat_ValuesThatRoundEqualGiveNoMove()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Rapid(new Point3(1.234, 0, 5)); w.Rapid(new Point3(1.233, 0, 5)); });
        var lines = Run(d, mop, path, Minimal + "\n[Options]\nNumber Format=#.#0\n");
        Assert.Equal(new[] { "G0 X1.23 Y.0 Z5.0" }, lines);
    }

    // ------------------------------------------------------------ machining options

    [Fact]
    public void MachiningOptions_RoundTripThroughTheDrawingFile()
    {
        var d = new Drawing("opts");
        var m = d.Machining;
        m.OutFile = "out.nc";
        m.PostProcessor = "Mach3";
        m.PostProcessorMacros = "$shop=Main";
        m.CustomFileHeader = "(hello)|(world)";
        m.CustomFileFooter = "(bye)";
        m.ArcCenterMode = ArcCenterMode.IncrementalP2C;
        m.FastPlungeHeight = 0.25;
        m.VelocityMode = "ConstantVelocity";
        m.NumberFormat = "0.###";
        m.InnerTabScale = 2;
        m.OuterTabScale = 3;
        m.RebuildToolpathBeforePost = RebuildMode.IfNeeded;
        var l = DrawingFile.FromJson(DrawingFile.ToJson(d)).Machining;
        Assert.Equal(("out.nc", "Mach3", "$shop=Main"), (l.OutFile, l.PostProcessor, l.PostProcessorMacros));
        Assert.Equal(("(hello)|(world)", "(bye)"), (l.CustomFileHeader, l.CustomFileFooter));
        Assert.Equal((ArcCenterMode.IncrementalP2C, 0.25, "ConstantVelocity", "0.###"), (l.ArcCenterMode, l.FastPlungeHeight, l.VelocityMode, l.NumberFormat));
        Assert.Equal((2.0, 3.0, RebuildMode.IfNeeded), (l.InnerTabScale, l.OuterTabScale, l.RebuildToolpathBeforePost));
    }

    // ------------------------------------------------------------ structure and macros

    [Fact]
    public void PostFile_CustomMacroAndLiteralLines()
    {
        var (d, mop) = Setup();
        d.Machining.PostProcessorMacros = "$o=1234";
        var post = "[Post File]\n%\nO{$o}\n{$header}\n{$mops}\n{$footer}\n%\n[Header]\n(head)\n[MOP]\n(mop)\n[Footer]\n(foot)\n";
        var lines = Run(d, mop, new Toolpath(), post);
        Assert.Equal(new[] { "%", "O1234", "(head)", "(mop)", "(foot)", "%" }, lines);
    }

    [Fact]
    public void PostProcessorMacros_DefaultsFromThePostAreOverriddenByTheDrawing()
    {
        var (d, mop) = Setup();
        var post = "[Post File]\n{$shop} {$other}\n[Post Processor Macros]\n$shop=Default\n$other=X\n";
        Assert.Equal(new[] { "Default X" }, Run(d, mop, new Toolpath(), post));
        d.Machining.PostProcessorMacros = "$shop=Main";
        Assert.Equal(new[] { "Main X" }, Run(d, mop, new Toolpath(), post));
    }

    [Fact]
    public void UnknownMacro_IsReportedAndExpandsToNothing()
    {
        var (d, mop) = Setup();
        var result = GcodePost.Produce(d, PostDefinition.Parse("t", "[Post File]\nA{$nope}B\n"), new[] { Job(d, mop, new Toolpath()) }, Now);
        Assert.Equal("AB\n", result.Text);
        Assert.Contains(result.Warnings, w => w.Contains("nope"));
    }

    [Fact]
    public void MacroCatalogue_MopStockPartAndDrawingValues()
    {
        var (d, mop) = Setup();
        d.Machining.Stock = new Stock { SizeX = 100, SizeY = 60, SizeZ = 12.7, OffsetX = 1, OffsetY = 2, Surface = 0 };
        mop.Name = "Face (rough)";
        mop.Tag = "tg";
        mop.Properties.SetValue(MopProp.TargetDepth, -3.0);
        mop.Properties.SetValue(MopProp.CustomMopHeader, "(h1)|(h2 $mop.name)");
        var post = "[Post File]\n{$mop.name} {$mop.tag} {$part.name} {$cbfile.name}\n{$stock.xsize} {$stock.ysize} {$stock.zsize} {$stock.xoffset} {$-stock.yoffset} {$stock_z}\n"
            + "{$mop.cutfeedrate} {$mop.plungefeedrate} {$mop.clearanceplane} {$mop.targetdepth} {$comment}x{$endcomment} {$date}\n{$mop.header}\n";
        var lines = Run(d, mop, new Toolpath(), post);
        Assert.Equal("Face [rough] tg Part1 job", lines[0]);
        Assert.Equal("100 60 12.7 1 -2 12.7", lines[1]);
        Assert.Equal("100 50 5 -3 (x) 2026-10-07 12:00:00", lines[2]);
        Assert.Equal(new[] { "(h1)", "(h2 Face [rough])" }, lines[3..]);
    }

    [Fact]
    public void ToolMacros_ToolTableAndToolChanges()
    {
        var (d, mop) = Setup();
        var lib = new ToolLibrary("Standard-mm");
        lib.Add(new Tool { Index = 1, Name = "Mill 6", Diameter = 6 });
        lib.Add(new Tool { Index = 3, Name = "Special", Diameter = 3, ToolChange = "(special {$tool.diameter})|T{$tool.index} M6 {$post.toolchange}" });
        var mop2 = d.Machining.AddMop(MopType.Pocket, Array.Empty<int>());
        var jobs = new[] { mop, mop2 }.Select((m, i) =>
        {
            var ctx = Ctx(d, m);
            return new MopJob(d.Machining.PartOf(m)!, m, ctx, new Toolpath(), i == 0 ? 1 : 3, ToolLookup.Resolve(lib, i == 0 ? 1 : 3));
        }).ToList();
        var post = "[Post File]\n{$header}\n{$mops}\n[Header]\n{$tooltable}\n{$toolchange(first)}\n[Tool Table Item]\nT{$tool.index}={$tool.name}/{$tool.diameter}\n"
            + "[MOP]\n{$toolchange}\nmop {$tool.index}\n[Tool Change]\nTC{$tool.index}\n";
        var lines = Lines(GcodePost.Produce(d, PostDefinition.Parse("t", post), jobs, Now).Text);
        Assert.Equal(new[] { "T1=Mill 6/6", "T3=Special/3", "TC1", "mop 1", "(special 3)", "T3 M6 TC3", "mop 3" }, lines);
    }

    [Fact]
    public void ToolNumberZero_NoToolChange()
    {
        var (d, mop) = Setup();
        var post = "[Post File]\n{$mops}\n[MOP]\n{$toolchange}\nx\n[Tool Change]\nT{$tool.index} M6\n";
        Assert.Equal(new[] { "x" }, Run(d, mop, new Toolpath(), post, tool: 0));
    }

    [Fact]
    public void CodeSections_UnitsDistanceVelocityWorkplaneSpindle()
    {
        var (d, mop) = Setup();
        d.Units = Units.Inch;
        d.Machining.VelocityMode = "ConstantVelocity";
        mop.Properties.SetValue(MopProp.SpindleSpeed, 12000.0);
        var post = "[Post File]\n{$units} {$distancemode} {$velocitymode} {$workplane}\n{$spindle} {$s}\n{$spindle}\n{$spindle(off)}\n{$cuttercomp(L)} {$endrewind}\n"
            + "[G Codes]\nUnits Inches=G20\nDistance Absolute=G90\nVelocity Mode ConstantVelocity=G64\nWorkplane XY=G17\nCutter Comp Left=G41\n"
            + "[M Codes]\nSpindle CW=M3\nSpindle Off=M5\nEnd Rewind=M30\n";
        Assert.Equal(new[] { "G20 G90 G64 G17", "M3 S12000", "M5", "G41 M30" }, Run(d, mop, new Toolpath(), post));
    }

    // ------------------------------------------------------------ moves

    [Fact]
    public void Modal_FeedWrittenOnceNonModalEveryTime()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Line(new Point3(1, 0, -1), FeedKind.Cut); w.Line(new Point3(2, 0, -1), FeedKind.Cut); w.Line(new Point3(2, 1, -1), FeedKind.Plunge); });
        var lines = Run(d, mop, path);
        Assert.Equal(new[] { "G1 X1 Y0 Z-1 F100", "X2", "Y1 F50" }, lines);
        var every = Run(d, mop, path, Minimal.Replace("{$_g1} {$_x} {$_y} {$_z} {$_f}", "{$g1} {$_x} {$_y} {$_z} {$f}"));
        Assert.Equal(new[] { "G1 X1 Y0 Z-1 F100", "G1 X2 F100", "G1 Y1 F50" }, every);
    }

    [Fact]
    public void Origin_IsSubtractedFromXAndY()
    {
        var (d, mop) = Setup();
        d.Machining.MachiningOrigin = new Point3(10, 20, 0);
        var path = Path(w => w.Rapid(new Point3(15, 20, 5)));
        Assert.Equal(new[] { "G0 X5 Y0 Z5" }, Run(d, mop, path));
        d.Machining.PartOf(mop)!.MachiningOrigin = new Point3(5, 5, 0);
        Assert.Equal(new[] { "G0 X10 Y15 Z5" }, Run(d, mop, path));
    }

    [Fact]
    public void FastPlunge_RapidDownThenFeed()
    {
        var (d, mop) = Setup();
        d.Machining.FastPlungeHeight = 0.1;
        var path = Path(w => { w.Rapid(new Point3(0, 0, 5)); w.Line(new Point3(0, 0, -2), FeedKind.Plunge); });
        Assert.Equal(new[] { "G0 X0 Y0 Z5", "Z-1.9", "G1 Z-2 F50" }, Run(d, mop, path));
        d.Machining.FastPlungeHeight = 0;
        Assert.Equal(new[] { "G0 X0 Y0 Z5", "G1 Z-2 F50" }, Run(d, mop, path));
    }

    [Fact]
    public void Arcs_CenterModes()
    {
        var (d, mop) = Setup();
        var path = Path(w =>
        {
            w.Rapid(new Point3(10, 0, 0));
            w.Arc(new Point3(0, 10, 0), new Point3(0, 0, 0), true, FeedKind.Cut);
        });
        string Arc(ArcCenterMode mode)
        {
            d.Machining.ArcCenterMode = mode;
            return Run(d, mop, path)[1];
        }
        Assert.Equal("G3 X0 Y10 I-10 J0 F100", Arc(ArcCenterMode.Default));
        Assert.Equal("G3 X0 Y10 I0 J0 F100", Arc(ArcCenterMode.Absolute));
        Assert.Equal("G3 X0 Y10 I10 J0 F100", Arc(ArcCenterMode.IncrementalP1C));
        Assert.Equal("G3 X0 Y10 I0 J-10 F100", Arc(ArcCenterMode.IncrementalCP2));
        Assert.Equal("G3 X0 Y10 I0 J10 F100", Arc(ArcCenterMode.IncrementalP2C));
    }

    [Fact]
    public void Arcs_AbsoluteCentreUsesMachineCoordinates()
    {
        var (d, mop) = Setup();
        d.Machining.ArcCenterMode = ArcCenterMode.Absolute;
        d.Machining.MachiningOrigin = new Point3(1, 1, 0);
        var path = Path(w => { w.Rapid(new Point3(11, 1, 0)); w.Arc(new Point3(1, 11, 0), new Point3(1, 1, 0), true, FeedKind.Cut); });
        Assert.Equal("G3 X0 Y10 I0 J0 F100", Run(d, mop, path)[1]);
    }

    [Fact]
    public void Arcs_ConvertToLinesStayWithinTolerance()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Rapid(new Point3(10, 0, 0)); w.Arc(new Point3(-10, 0, 0), new Point3(0, 0, 0), true, FeedKind.Cut); });
        var lines = Run(d, mop, path, Minimal + "\n[Options]\nArc Output=ConvertToLines\nArc To Lines Tolerance=0.01\n");
        Assert.All(lines, l => Assert.DoesNotContain("G3", l));
        var points = lines.Skip(1).Select(l => l.Split(' ').Where(t => t.StartsWith('X') || t.StartsWith('Y')).ToArray())
            .Where(t => t.Length == 2).Select(t => (X: double.Parse(t[0][1..]), Y: double.Parse(t[1][1..]))).ToList();
        Assert.True(points.Count > 10);
        Assert.Equal((-10, 0), (Math.Round(points[^1].X), Math.Round(points[^1].Y)));
        // every chord midpoint is within the tolerance of the circle
        var chain = new[] { (X: 10.0, Y: 0.0) }.Concat(points).ToList();
        for (var i = 1; i < chain.Count; i++)
        {
            var mid = ((chain[i - 1].X + chain[i].X) / 2, (chain[i - 1].Y + chain[i].Y) / 2);
            Assert.InRange(10 - Math.Sqrt(mid.Item1 * mid.Item1 + mid.Item2 * mid.Item2), 0, 0.0101);
        }
    }

    [Fact]
    public void Arcs_ShortOrHugeRadiusBecomeLines()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Rapid(new Point3(10, 0, 0)); w.Arc(new Point3(0, 10, 0), new Point3(0, 0, 0), true, FeedKind.Cut); });
        Assert.Equal("G1 X0 Y10 F100", Run(d, mop, path, Minimal + "\n[Options]\nMax Arc Radius=5\n")[1]);
        Assert.Equal("G1 X0 Y10 F100", Run(d, mop, path, Minimal + "\n[Options]\nMin Arc Length=100\n")[1]);
    }

    [Fact]
    public void Arcs_FullCircleIsWrittenAsOneArc()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Rapid(new Point3(10, 0, 0)); w.Arc(new Point3(10, 0, 0), new Point3(0, 0, 0), false, FeedKind.Cut); });
        Assert.Equal("G2 X10 Y0 I-10 J0 F100", Run(d, mop, path)[1]);
    }

    [Fact]
    public void ArcMacros_RadiusAndAngles()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Rapid(new Point3(10, 0, 0)); w.Arc(new Point3(0, 10, 0), new Point3(0, 0, 0), true, FeedKind.Cut); });
        var post = Minimal.Replace("Arc CCW={$_g3}", "Arc CCW=(r={$arc.radius} s={$arc.start} w={$arc.sweep} e={$arc.end} i={$arc.i} j={$arc.j} mx={$move.x}) {$_g3}");
        Assert.Equal("(r=10 s=0 w=90 e=90 i=-10 j=0 mx=0) G3 X0 Y10 I-10 J0 F100", Run(d, mop, path, post)[1]);
    }

    [Fact]
    public void Drill_CannedCycleCodesFollowPeckAndDwell()
    {
        var (d, mop) = Setup(MopType.Drill);
        Toolpath Holes(DrillCycle c) => Path(w => { w.Drill(new Point3(1, 1, 0), c); w.Drill(new Point3(5, 1, 0), c); w.Retract(); });
        var plain = Run(d, mop, Holes(new DrillCycle(-6, 1, 0, 0)), Minimal + "\n[G Codes]\nCanned Cycle Start=G98\nCanned Cycle End=G80\n");
        Assert.Equal(new[] { "G98", "G81 Z-6 R1 F50", "G81 X5", "G80" }, plain.Skip(1).ToArray());
        var peck = Run(d, mop, Holes(new DrillCycle(-6, 1, 2, 0)), Minimal)[1..];
        Assert.Equal("G83 Z-6 R1 Q2 F50", peck[0]);
        var dwell = Run(d, mop, Holes(new DrillCycle(-6, 1, 0, 0.5)), Minimal)[1..];
        Assert.Equal("G82 Z-6 R1 P0.5 F50", dwell[0]);
    }

    [Fact]
    public void Script_IsWrittenAsLinesAndResetsModalState()
    {
        var (d, mop) = Setup(MopType.Drill);
        var path = Path(w =>
        {
            w.Rapid(new Point3(1, 1, 5));
            w.Script("G73 X1 Y1|G80");
            w.Rapid(new Point3(1, 1, 5));
        });
        Assert.Equal(new[] { "G0 X1 Y1 Z5", "G73 X1 Y1", "G80", "G0 X1 Y1 Z5" }, Run(d, mop, path));
    }

    [Fact]
    public void ClearanceAndCheck()
    {
        var (d, mop) = Setup();
        var post = Minimal.Replace("[MOP]\n{$blocks}", "[MOP]\n{$clearance}\n{$check(3,4,-1)}\n{$check(3,4,-1)}\n{$set(z,NaN)}{$clearance}");
        Assert.Equal(new[] { "G0 Z5", "X3 Y4", "G1 Z-1 F50", "G0 Z5" }, Run(d, mop, new Toolpath(), post));
    }

    [Fact]
    public void StartAndEndCut_AroundCutsBelowTheSurface()
    {
        var (d, mop) = Setup();
        mop.Properties.SetValue(MopProp.StockSurface, 0.0);
        d.Machining.FastPlungeHeight = 0;
        var path = Path(w =>
        {
            w.Rapid(new Point3(0, 0, 5));
            w.Line(new Point3(0, 0, -1), FeedKind.Plunge);
            w.Line(new Point3(5, 0, -1), FeedKind.Cut);
            w.Rapid(new Point3(5, 0, 5));
        });
        var lines = Run(d, mop, path, Minimal + "\n[Start Cut]\nM3\n[End Cut]\nM5\n");
        Assert.Equal(new[] { "G0 X0 Y0 Z5", "M3", "G1 Z-1 F50", "X5 F100", "M5", "G0 Z5" }, lines);
    }

    // ------------------------------------------------------------ output pipeline

    [Fact]
    public void LineNumbers_PrefixFormatSkipAndIncrement()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Rapid(new Point3(1, 0, 5)); w.Rapid(new Point3(2, 0, 5)); });
        var post = "[Post File]\n(start)\n{$mops}\n[MOP]\n{$blocks}\n[Moves]\nRapid=G0 {$_x}\n[Line Numbering]\nAdd Line Numbers=true\nLine Number Prefix=N\n"
            + "Line Number Start=10\nLine Number Increment=10\nLine Number Format=0000\nLine Number Skip=(\nLine Number Space After=true\n";
        Assert.Equal(new[] { "(start)", "N0010 G0 X1", "N0020 G0 X2" }, Run(d, mop, path, post));
    }

    [Fact]
    public void UpperCase_AndEndOfLine()
    {
        var (d, mop) = Setup();
        var post = "[Post File]\ng1 x1.0 (note)\n[Options]\nUpper Case=true\nEnd Of Line=\\r\\n\n";
        var text = GcodePost.Produce(d, PostDefinition.Parse("t", post), new[] { Job(d, mop, new Toolpath()) }, Now).Text;
        Assert.Equal("G1 X1.0 (NOTE)\r\n", text);
    }

    [Fact]
    public void PostDefinition_RepeatedKeySectionMerges()
    {
        var post = PostDefinition.Parse("t", "[M Codes]\nStop=M0\n[M Codes]\nEnd Rewind=M2\n");
        Assert.Equal(("M0", "M2"), (post.Value("M Codes", "Stop"), post.Value("M Codes", "End Rewind")));
    }

    [Fact]
    public void ShippedPosts_ParseAndProduceCleanFiles()
    {
        var (d, mop) = Setup();
        var path = Path(w => { w.Rapid(new Point3(0, 0, 5)); w.Line(new Point3(0, 0, -1), FeedKind.Plunge); w.Line(new Point3(5, 0, -1), FeedKind.Cut); w.Retract(); });
        foreach (var post in DefaultPosts.Shipped())
        {
            var result = GcodePost.Produce(d, post, new[] { Job(d, mop, path, 1) }, Now);
            Assert.Empty(result.Warnings);
            Assert.Contains("G21", result.Text.ToUpperInvariant());
            Assert.Contains("T1 M6", result.Text.ToUpperInvariant().Replace("N0020 ", "").Replace("N0030 ", ""));
        }
        Assert.Equal(new[] { "Generic", "Mach3", "LinuxCNC", "Fanuc", "Lathe", "RotaryX", "RotaryY", "Mach3-Simulator" }, DefaultPosts.Shipped().Select(p => p.Name));
    }

    [Fact]
    public void PostFiles_LoadAllReadsCamppFilesInOrder()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            PostFiles.InstallShipped(folder);
            File.WriteAllText(System.IO.Path.Combine(folder, "Own.campp"), "[Post File]\nhi\n");
            var posts = PostFiles.LoadAll(folder);
            Assert.Equal(9, posts.Count);
            Assert.Contains(posts, p => p.Name == "Own" && p.Text("Post File") == "hi");
        }
        finally { Directory.Delete(folder, true); }
    }

    // ------------------------------------------------------------ rotary wrap

    [Theory]
    [InlineData("RotaryX", "A")]
    [InlineData("RotaryY", "B")]
    public void RotaryWrapTurnsUnrolledDirectionIntoAngle(string post, string letter)
    {
        var (d, mop) = Setup();
        mop.Properties.SetValue(MopProp.StockSurface, 10.0);
        var spinX = post == "RotaryX";
        var path = Path(w =>
        {
            w.Rapid(new Point3(0, 0, 5));
            w.Line(spinX ? new Point3(5, Math.PI * 10, -1) : new Point3(Math.PI * 10, 5, -1), FeedKind.Cut);
        });
        var p = DefaultPosts.Shipped().First(x => x.Name == post);
        var text = GcodePost.Produce(d, p, new[] { Job(d, mop, path) }, Now).Text;
        var feed = Lines(text).Last(l => l.StartsWith("G1"));
        Assert.Contains(spinX ? "X5" : "Y5", feed);
        Assert.Contains($"{letter}180", feed);
        Assert.DoesNotContain(spinX ? "Y" : "X", feed.Replace("X5", "").Replace("Y5", ""));
    }
}

public class GcodeOutputTests
{
    private static readonly DateTime Now = new(2026, 10, 7, 12, 0, 0);

    /// <summary>Tool 1 is the plate's 1/8 in cutter, tool 2 a 0.5 in one for the spiral hole.</summary>
    private static ToolLibrary PlateTools(Units units)
    {
        var lib = new ToolLibrary(units == Units.Mm ? "Default-mm" : "Default-in") { NameFormat = "Tool" };
        lib.Add(new Tool { Index = 1, Diameter = 0.125 });
        lib.Add(new Tool { Index = 2, Diameter = 0.5 });
        return lib;
    }

    private static GcodeLibraries Libraries(Units units = Units.Inch) => new(
        new[] { new PresetLibrary(units == Units.Mm ? "Standard-mm" : "Standard-in") },
        new[] { PlateTools(units) },
        DefaultPosts.Shipped());

    /// <summary>Scenario 1 of acceptance-scenarios.md: stepper mounting plate, in inches.</summary>
    private static Drawing Plate()
    {
        var d = new Drawing("plate") { Units = Units.Inch };
        // plate outline: 5 x 2.375 rectangle centred on the origin (as Center (Extents) leaves it)
        d.AddEntity(new RectangleEntity { LowerLeft = new Point3(-2.5, -1.1875, 0), Width = 5, Height = 2.375 });
        var big = d.AddEntity(new CircleEntity { Center = Point3.Origin, Diameter = 1.5 });
        var small = d.AddEntity(new CircleEntity { Center = Point3.Origin, Diameter = 0.5 });
        var points = new PointListEntity();
        points.Points.AddRange(new[] { new Point3(0.928, 0.928, 0), new Point3(0.928, -0.928, 0), new Point3(-0.928, -0.928, 0), new Point3(-0.928, 0.928, 0) });
        var holes = d.AddEntity(points);
        void Common(Mop m, double surface, double target)
        {
            m.Properties.SetValue(MopProp.ToolNumber, 1.0);
            m.Properties.SetValue(MopProp.StockSurface, surface);
            m.Properties.SetValue(MopProp.TargetDepth, target);
            m.Properties.SetValue(MopProp.CutFeedrate, 7.0);
            m.Properties.SetValue(MopProp.PlungeFeedrate, 2.0);
            m.Properties.SetValue(MopProp.ClearancePlane, 0.1);
        }
        var pocket = d.Machining.AddMop(MopType.Pocket, new[] { big.Id });
        Common(pocket, 0, -0.064);
        pocket.Properties.SetValue(MopProp.DepthIncrement, 0.02);
        var profile = d.Machining.AddMop(MopType.Profile, new[] { small.Id });
        Common(profile, -0.064, -0.51);
        profile.Properties.SetValue(MopProp.DepthIncrement, 0.02);
        profile.Properties.SetValue(MopProp.InsideOutside, "Inside");
        var drill = d.Machining.AddMop(MopType.Drill, new[] { holes.Id });
        Common(drill, 0, -0.51);
        drill.Properties.SetValue(MopProp.PlungeFeedrate, 4.0);
        drill.Properties.SetValue(MopProp.DrillingMethod, "SpiralMill_CW");
        drill.Properties.SetValue(MopProp.HoleDiameter, 0.1406);
        return d;
    }

    [Fact]
    public void Scenario1_PlateProducesOneCleanFile()
    {
        var d = Plate();
        // geometry (acceptance-scenarios.md scenario 1): rectangle 5 x 2.375 centred on the origin,
        // circles of diameter 1.5 and 0.5 centred on the origin
        var rect = d.AllEntities.OfType<RectangleEntity>().Single();
        Assert.Equal((5.0, 2.375), (rect.Width, rect.Height));
        var box = rect.Extents();
        Assert.Equal((-2.5, -1.1875, 2.5, 1.1875), (box.Min.X, box.Min.Y, box.Max.X, box.Max.Y));
        Assert.Equal(new[] { 1.5, 0.5 }, d.AllEntities.OfType<CircleEntity>().Select(c => c.Diameter).OrderByDescending(v => v).ToArray());
        Assert.All(d.AllEntities.OfType<CircleEntity>(), c => Assert.Equal((0.0, 0.0), (c.Center.X, c.Center.Y)));
        var result = GcodeProducer.Produce(d, Libraries(), Now);
        var lines = result.Text.TrimEnd('\n').Split('\n');
        Assert.DoesNotContain(result.Warnings, w => w.StartsWith("Error:"));
        Assert.Contains("G20", lines);
        Assert.Single(lines, l => l.StartsWith("T1 M6"));
        Assert.Equal(new[] { "(Pocket1)", "(Profile1)", "(Drill1)" }, lines.Where(l => l.StartsWith("(") && !l.Contains("plate") && !l.Contains("Tool") && !l.Contains("T1")).ToArray());
        Assert.Contains(lines, l => l.StartsWith("G2 ") || l.StartsWith("G3 "));
        Assert.Equal("M30", lines[^1]);
        // pocket: exactly four cutting levels; profile: 23 levels from -0.084 to -0.51
        var pocket = lines.SkipWhile(l => l != "(Pocket1)").TakeWhile(l => l != "(Profile1)").ToList();
        Assert.Equal(new[] { "-0.02", "-0.04", "-0.06", "-0.064" }, ZLevels(pocket).Where(z => z <= 0).Select(z => z.ToString("0.###")).ToArray());
        var profile = lines.SkipWhile(l => l != "(Profile1)").TakeWhile(l => l != "(Drill1)").ToList();
        var levels = ZLevels(profile).Where(z => z < 0).ToList();
        Assert.Equal(23, levels.Count);
        Assert.Equal((-0.084, -0.51), (levels[0], levels[^1]));
        // drill: spiral-milled CW holes; final-pass arc endpoints ride the cutter-radius circle
        // ((hole diameter - tool diameter) / 2) around each hole centre, arcs posted with I/J, never R
        var drillLines = lines.SkipWhile(l => l != "(Drill1)").Skip(1).ToList();
        var centres = new[] { (0.928, 0.928), (0.928, -0.928), (-0.928, -0.928), (-0.928, 0.928) };
        var radius = (0.1406 - 0.125) / 2;
        double x = 0, y = 0, z = 0, zMin = 0;
        var finalPass = new List<(double X, double Y)>();
        var modal = 0; // helical arcs are split at half-turns; the second half is a modal G2 continuation
        foreach (var line in drillLines)
        {
            if (line.StartsWith("G0")) modal = 0;
            else if (line.StartsWith("G1")) modal = 1;
            else if (line.StartsWith("G2")) modal = 2;
            else if (line.StartsWith("G3")) modal = 3;
            var hasCoord = false;
            var hasZ = false;
            foreach (var t in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (t.Length > 1 && (t[0] == 'X' || t[0] == 'Y' || t[0] == 'Z')
                    && double.TryParse(t[1..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
                {
                    hasCoord = true;
                    if (t[0] == 'X') x = v; else if (t[0] == 'Y') y = v; else { z = v; hasZ = true; }
                }
            }
            var isArc = (modal == 2 || modal == 3) && hasCoord;
            if (isArc)
            {
                Assert.Equal(2, modal); // spiral mill is clockwise
                Assert.Contains(" I", line);
                Assert.Contains(" J", line);
                Assert.DoesNotContain(" R", line);
                if (Math.Abs(z + 0.51) < 0.0001) finalPass.Add((x, y));
            }
            if (modal >= 1 && hasZ) zMin = Math.Min(zMin, z);
        }
        Assert.DoesNotContain(drillLines, l => l.StartsWith("G3")); // spiral mill is clockwise
        Assert.Equal(-0.51, zMin, 6);
        foreach (var (cx, cy) in centres)
            Assert.Contains(finalPass, p => Math.Abs(Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy)) - radius) < 0.001);
        // deterministic
        Assert.Equal(result.Text, GcodeProducer.Produce(Plate(), Libraries(), Now).Text);
    }

    /// <summary>Distinct Z levels in order of first appearance, ignoring clearance and fast plunge approaches.</summary>
    private static List<double> ZLevels(List<string> lines)
    {
        var levels = new List<double>();
        foreach (var line in lines.Where(l => l.StartsWith("G1") && l.Contains('Z')))
        {
            var z = double.Parse(line.Split(' ').First(t => t[0] == 'Z')[1..], System.Globalization.CultureInfo.InvariantCulture);
            if (!levels.Contains(z)) levels.Add(z);
        }
        return levels;
    }

    [Fact]
    public void Scope_PartAndMopAndSkippedErrors()
    {
        var d = Plate();
        var all = d.Machining.AllMops.ToList();
        var one = GcodeProducer.Produce(d, Libraries(), Now, mop: all[1]).Text;
        Assert.Contains("(Profile1)", one);
        Assert.DoesNotContain("(Pocket1)", one);
        Assert.Contains("G20", one); // each output stands alone
        all[0].Enabled = false;
        var enabled = GcodeProducer.Produce(d, Libraries(), Now).Text;
        Assert.DoesNotContain("(Pocket1)", enabled);
        // a MOP with an error is skipped, the others are still output
        all[2].Properties.SetValue(MopProp.DrillingMethod, "SpiralMill_CW");
        all[2].Properties.SetValue(MopProp.ToolNumber, 2.0);
        var skipped = GcodeProducer.Produce(d, Libraries(), Now);
        Assert.Contains("(Profile1)", skipped.Text);
    }

    [Fact]
    public void MopWithoutSources_IsReportedAndOthersAreStillOutput()
    {
        var d = Plate();
        d.Machining.AddMop(MopType.Profile, Array.Empty<int>());
        var result = GcodeProducer.Produce(d, Libraries(), Now);
        Assert.Contains(result.Warnings, w => w.Contains("Profile2"));
        Assert.Contains("(Profile1)", result.Text);
    }

    [Fact]
    public void PostChoice_ByNameAndDefault()
    {
        var d = Plate();
        d.Machining.PostProcessor = "Fanuc";
        var fanuc = GcodeProducer.Produce(d, Libraries(), Now).Text;
        Assert.StartsWith("%\nO1\n", fanuc);
        Assert.Contains("N0010", fanuc);
        d.Machining.PostProcessor = "Missing";
        Assert.StartsWith("(plate 2026-10-07 12:00:00)", GcodeProducer.Produce(d, Libraries(), Now).Text);
    }

    [Fact]
    public void FileNamesAndBackups()
    {
        var d = Plate();
        var part = d.Machining.Parts[0];
        Assert.Equal("plate.nc", GcodeProducer.SuggestedName(d, ".nc"));
        Assert.Equal("plate.Part1.nc", GcodeProducer.SuggestedName(d, ".nc", part));
        Assert.Equal("plate.Part1.Pocket1.nc", GcodeProducer.SuggestedName(d, ".nc", part, part.Mops[0]));
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = System.IO.Path.Combine(folder, "out.nc");
            GcodeProducer.Write(path, "one\n", 2);
            GcodeProducer.Write(path, "two\n", 2);
            GcodeProducer.Write(path, "three\n", 2);
            Assert.Equal(("three\n", "two\n", "one\n"), (File.ReadAllText(path), File.ReadAllText(path + ".b1"), File.ReadAllText(path + ".b2")));
        }
        finally { Directory.Delete(folder, true); }
    }
}

public class SystemFolderTests
{
    [Fact]
    public void Expand_ReplacesPathMacros()
    {
        Assert.Equal("/u/CutSense", SystemFolder.Expand("{$user}/CutSense", user: "/u"));
        Assert.Equal("/c/x/h", SystemFolder.Expand("{$common}/x/{$home}", common: "/c", home: "h"));
    }

    [Fact]
    public void EnsureCreated_MakesFoldersAndShippedContentOnceAndKeepsEdits()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var system = new SystemFolder(root);
            system.EnsureCreated();
            Assert.All(SystemFolder.SubFolders, s => Assert.True(Directory.Exists(System.IO.Path.Combine(root, s))));
            var libs = system.LoadLibraries();
            Assert.Equal(new[] { "Standard-in", "Standard-mm" }, libs.Presets.Select(l => l.Name).OrderBy(n => n));
            Assert.Equal(new[] { "Default-in", "Default-mm" }, libs.Tools.Select(l => l.Name).OrderBy(n => n));
            Assert.Equal(8, libs.Posts.Count);
            Assert.NotNull(libs.Tools.First(l => l.Name == "Default-mm").Find(4));
            File.WriteAllText(System.IO.Path.Combine(system.Post, "Generic.campp"), "[Post File]\nedited\n");
            system.EnsureCreated();
            Assert.Equal("edited", system.LoadLibraries().Posts.First(p => p.Name == "Generic").Text("Post File"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void ProduceFromSavedDrawingAndSystemFolder_MatchesInMemoryRun()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var system = new SystemFolder(root);
            system.EnsureCreated();
            var d = new Drawing("box");
            var circle = d.AddEntity(new CircleEntity { Center = Point3.Origin, Diameter = 20 });
            var mop = d.Machining.AddMop(MopType.Profile, new[] { circle.Id });
            mop.Properties.SetValue(MopProp.ToolNumber, 1.0);
            mop.Properties.SetValue(MopProp.TargetDepth, -2.0);
            mop.Properties.SetValue(MopProp.DepthIncrement, 1.0);
            var path = System.IO.Path.Combine(root, "box.cts");
            DrawingFile.Save(d, path);
            var now = new DateTime(2026, 10, 7);
            var loaded = GcodeProducer.Produce(DrawingFile.Load(path), system.LoadLibraries(), now).Text;
            var memory = GcodeProducer.Produce(d, new GcodeLibraries(ShippedLibraries.Presets(), ShippedLibraries.Tools(), DefaultPosts.Shipped()), now).Text;
            Assert.Equal(memory, loaded);
            Assert.Contains("G21", loaded);
            Assert.Contains("G1 ", loaded);
        }
        finally { Directory.Delete(root, true); }
    }
}
