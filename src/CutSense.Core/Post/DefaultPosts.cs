// WHAT: The post processors shipped with CutSense (gcode-postprocessor.md, Scope): Generic (the default),
// Mach3, LinuxCNC, Fanuc-style, Lathe and Mach3 with simulator stock macros, as `.campp` text.
// HOW: Every post is assembled from the same section texts; a variant replaces only the parts in which it
// differs (header, footer, tool change, codes, options). The text is parsed with PostDefinition.Parse,
// the same path as a post file loaded from the system folder.
namespace CutSense.Core.Post;

public static class DefaultPosts
{
    public const string DefaultName = "Generic";

    private const string Common = """
        [Post File]
        {$header}
        {$mops}
        {$footer}

        [MOP]
        {$comment}{$mop.name}{$endcomment}
        {$toolchange}
        {$velocitymode}
        {$workplane}
        {$mop.header}
        {$spindle} {$s}
        {$blocks}
        {$mop.footer}

        [Tool Table Item]
        {$comment}T{$tool.index} D={$tool.diameter}{$endcomment}

        [Tool Change]
        {$clearance}
        {$comment}{$tool.name}{$endcomment}
        T{$tool.index} M6

        [Moves]
        Rapid={$_g0} {$_x} {$_y} {$_z}
        Feed Move={$_g1} {$_x} {$_y} {$_z} {$_f}
        Arc CW={$_g2} {$x} {$y} {$_z} {$i} {$j} {$_f}
        Arc CCW={$_g3} {$x} {$y} {$_z} {$i} {$j} {$_f}

        [Canned Cycles]
        Drill={$g81} {$_x} {$_y} {$_z} {$_r} {$_f}
        Drill Dwell={$g82} {$_x} {$_y} {$_z} {$_r} {$p} {$_f}
        Drill Peck={$g83} {$_x} {$_y} {$_z} {$_r} {$_q} {$_f}

        [G Codes]
        G0=G0
        G1=G1
        G2=G2
        G3=G3
        G81=G81
        G82=G82
        G83=G83
        Arc Center Absolute=G90.1
        Arc Center Incremental=G91.1
        Canned Cycle Start=G98
        Canned Cycle End=G80
        Cutter Comp Off=G40
        Cutter Comp Left=G41
        Cutter Comp Right=G42
        Distance Absolute=G90
        Distance Incremental=G91
        Units Inches=G20
        Units Metric=G21
        Velocity Mode ExactStop=G61
        Velocity Mode ConstantVelocity=G64
        Workplane XY=G17
        Workplane XZ=G18
        Workplane YZ=G19

        [M Codes]
        End Rewind=M30
        Repeat=M47
        Spindle CW=M3
        Spindle CCW=M4
        Spindle Off=M5
        Stop=M0
        """;

    private const string GenericHeader = """
        [Header]
        {$comment}{$cbfile.name} {$date}{$endcomment}
        {$tooltable}
        {$cbfile.header}
        {$units}
        {$distancemode}
        {$arccentermode}
        {$clearance}
        """;

    private const string GenericFooter = """
        [Footer]
        {$clearance}
        {$cbfile.footer}
        {$spindle(off)}
        {$endrewind}
        """;

    private const string GenericOptions = """
        [Options]
        Arc Output=Normal
        Arc To Lines Tolerance=0.001
        Arc Center Mode=Default
        Comment=(
        End Comment=)
        End Of Line=\n
        Min Arc Length=0.0001
        Max Arc Radius=1000000
        Number Format=
        Rapid Down To Clearance=true
        Upper Case=false
        """;

    private const string NoNumbers = """
        [Line Numbering]
        Add Line Numbers=false
        """;

    private const string RotaryMoves = "[Moves]\nRapid={$_g0} {$_x} {$_y} {$_z} {$_a}\nFeed Move={$_g1} {$_x} {$_y} {$_z} {$_a} {$_f}";

    private static PostDefinition Make(string name, string header, string footer, string options, string numbering, string extra = "") =>
        PostDefinition.Parse(name, string.Join("\n\n", Common, header, footer, options, numbering, extra));

    public static List<PostDefinition> Shipped() => new()
    {
        Make("Generic", GenericHeader, GenericFooter, GenericOptions, NoNumbers),
        Make("Mach3", GenericHeader.Replace("{$distancemode}", "{$distancemode}\nG54"), GenericFooter, GenericOptions, NoNumbers),
        Make("LinuxCNC", GenericHeader.Replace("{$distancemode}", "{$distancemode}\nG54"), GenericFooter, GenericOptions, NoNumbers,
            "[M Codes]\nEnd Rewind=M2"),
        Make("Fanuc", """
            [Header]
            %
            O{$o}
            {$comment}{$cbfile.name}{$endcomment}
            {$tooltable}
            {$cbfile.header}
            {$units}
            {$distancemode}
            {$arccentermode}
            {$clearance}
            """, """
            [Footer]
            {$clearance}
            {$cbfile.footer}
            {$spindle(off)}
            {$endrewind}
            %
            """, GenericOptions.Replace("Upper Case=false", "Upper Case=true"), """
            [Line Numbering]
            Add Line Numbers=true
            Line Number Format=0000
            Line Number Increment=10
            Line Number Prefix=N
            Line Number Skip=(%O
            Line Number Space After=true
            Line Number Start=10
            """, "[Post Processor Macros]\n$o=1"),
        Make("Lathe", GenericHeader.Replace("{$arccentermode}\n", ""), GenericFooter,
            GenericOptions + "\nLathe X Mode=Diameter\nLathe Tool Radius Offset=false", NoNumbers,
            "[Moves]\nRapid={$_g0} {$_x} {$_z}\nFeed Move={$_g1} {$_x} {$_z} {$_f}\n\n[MOP]\n{$comment}{$mop.name}{$endcomment}\n{$toolchange}\n{$workplane}\n{$xmode}\n{$mop.header}\n{$spindle} {$s}\n{$blocks}\n{$mop.footer}\n\n[G Codes]\nX Mode Diameter=G7\nX Mode Radius=G8"),
        Make("RotaryX", GenericHeader.Replace("{$arccentermode}\n", ""), GenericFooter,
            GenericOptions + "\nRotary Wrap=true\nAxis Of Spin=X\nRotary Axis=A", NoNumbers, RotaryMoves),
        Make("RotaryY", GenericHeader.Replace("{$arccentermode}\n", ""), GenericFooter,
            GenericOptions + "\nRotary Wrap=true\nAxis Of Spin=Y\nRotary Axis=B", NoNumbers, RotaryMoves.Replace("{$_a}", "{$_b}")),
        Make("Mach3-Simulator", GenericHeader.Replace("{$cbfile.header}", "{$comment}STOCK/BLOCK,{$stock.width},{$stock.length},{$stock.height},{$stock_x},{$stock_y},{$stock_z}{$endcomment}\n{$cbfile.header}")
            .Replace("{$distancemode}", "{$distancemode}\nG54"), GenericFooter, GenericOptions, NoNumbers),
    };
}
