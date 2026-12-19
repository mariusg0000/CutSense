# Gcode postprocessor

WHAT: CutSense-owned `.campp` post files: loading, sections, options, macro expansion, modal registers, number formatting, line numbering, rotary wrapping, shipped posts.
HOW: `PostDefinition.Parse` parses sections; `GcodePost.Produce` sequentially evaluates post file, MOP jobs, moves, canned cycles, header/footer; `PostFiles.LoadAll` loads system folder. Production/destination in [output.md](output.md); operations produce toolpaths and lathe/rotary consume post in [../cam/](../cam/).

## Scope

- In scope: post file format, main/tool/code sections, options, macros, modal output, shipped posts, rotary option behaviour in post.
- Out of scope: destination, naming, backups, diagnostics policy ([output.md](output.md)); MOP generation ([../cam/](../cam/)); simulator/backplot consumption ([../cam/simulator.md](../cam/simulator.md), [../cam/backplot.md](../cam/backplot.md)).

## Constraints

- CutSense loads `.campp` files only; reference-product post files not loaded.
- Delivered lathe macro name is `$xmode`, not legacy `$lathexmode`; `$lathexmode` is unknown macro.
- `$distancemode` always writes Distance Absolute code; incremental distance output unsupported.
- `$cuttercomp` writes code only; post computes no cutter compensation.
- Modal state tracked from generator registers and formatted values, not by parsing generated file text.

## Requirements

### [X] `.campp` section format
`[Section]` headings; text sections kept verbatim with trailing blank lines dropped; key sections `G Codes`, `M Codes`, `Moves`, `Canned Cycles`, `Options`, `Line Numbering`, `Post Processor Macros` parsed as `key=value` at first `=`; blank and `#` lines ignored; section/key names case-insensitive; later duplicate key wins; `$` trimmed from key names.
Sources: `src/CutSense.Core/Post/PostDefinition.cs` (`Parse`)
Sources: `src/CutSense.Core/Post/PostDefinition.cs` (`PostDefinition`)

### [X] Load, install shipped, reload, edit externally
System post folder `.campp` files loaded in ordinal file-name order. Shipped posts installed only when file missing. Reload Post Processors re-reads folder. System tree lists posts; Edit in text editor opens `<name>.campp` in configured gcode editor.
Sources: `src/CutSense.Core/Post/PostFiles.cs` (`LoadAll`)
Sources: `src/CutSense.Core/Post/PostFiles.cs` (`InstallShipped`)
Sources: `src/CutSense.Core/Session/Workspace.cs` (`ReloadPosts`)
Sources: `src/CutSense.App/MainWindow.Tools.cs` (`MainWindow`)

### [ ] System-tab post management commands
Description: New, Copy, Paste, Rename, Delete, Set As Default commands on post list; default marked, used when drawing names none.
Acceptance: Copy and rename post, select it in drawing, produced gcode changes; Set As Default makes blank Post Processor use it; externally added file appears after Reload.

### [X] Post selection and fallback
Named post selected from loaded posts; blank or unknown name falls back to default post `Generic`, then first loaded post.
Sources: `src/CutSense.Core/Post/GcodeProducer.cs` (`FindPost`)
Sources: `src/CutSense.Core/Post/DefaultPosts.cs` (`DefaultName`)

### [X] Main sections: Post File, Header, Footer, MOP, Start/End Cut
`{$header}`/`{$footer}`/`{$mops}` expand sections; Post File literal lines preserved; MOP section repeated per job; Start Cut emitted on feed entry below stock surface; End Cut emitted on rapid or feed at/above stock surface.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)

### [X] Tool table and tool change sections
Tool Table Item expands once per used tool in tool-number order. Tool Change expands on tool change; unchanged tool gives blank, `toolchange(first)` forces first. Library tool Tool Change text overrides post section per tool; `{$post.toolchange}` inserts post definition inside override.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)

### [X] Code definition sections
G Codes, M Codes, Moves, Canned Cycles define code text/templates: G0/G1/G2/G3, G81/G82/G83, arc-centre, canned start/end, cutter comp, distance, units, velocity, workplane, X-mode codes; M end/rewind/repeat/spindle/stop; Rapid/Feed/Arc CW/Arc CCW move templates; Drill/Dwell/Peck canned templates.
Sources: `src/CutSense.Core/Post/PostDefinition.cs` (`Parse`)
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)

### [X] Delivered post options
Arc Output `Normal`/`ConvertToLines`/`HelixConvertToLines`; Arc To Lines Tolerance; Arc Center Mode `Absolute`/`IncrementalP1C`/`IncrementalCP2`/`IncrementalP2C` with Incremental C-P1 default; Comment/End Comment; End Of Line with `\r`, `\n`, `\t` unescaped; shipped keys `Min Arc Length`, `Max Arc Radius`; Number Format; Rapid Down To Clearance; Upper Case; Lathe X Mode and Lathe Tool Radius Offset; rotary keys in rotary requirement. Tiny/huge arcs outside Min/Max become single feed/line move.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)
Sources: `src/CutSense.Core/Post/NumberFormat.cs` (`Format`)

### [ ] Missing post options: Invert Arcs, Clearance Plane Axis, Suppress Parser Errors
Description: No delivered option keys found for Invert Arcs, Clearance Plane Axis, Suppress Parser Errors.
Acceptance: Invert Arcs swaps CW/CCW output; Clearance Plane Axis selects clearance axis incl. lathe X; Suppress Parser Errors suppresses internal parse diagnostics for non-standard dialect.

### [X] Number formatting and modal suppression
Pattern `#` = optional digit, `0` = always digit; rounding half away from zero. Value unchanged after formatting suppresses repeated register output in modal move templates. Coordinate moves unchanged after formatting produce no move.
Sources: `src/CutSense.Core/Post/NumberFormat.cs` (`Format`)

### [X] Line numbering
Add Line Numbers with Prefix, Start, Increment, Format (`0` zero-pads, `#` space-pads), Skip first-nonblank-character list, Space After; applied before Upper Case and End Of Line conversion.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)

### [X] Macro evaluation, modal registers, custom macros
Both `{$macro}` and `$macro` forms expand; empty template lines dropped, repeated spaces collapsed. Registers `x y z a b c i j f r p q` write letter+value; `$_reg` and `$_g0`...`$_g83` write only on change; `$regneg` reversed sign, `$regabs` absolute. `$set(reg,value)` sets without output, `NaN` clears. Custom macros from post defaults overridden by Machining Post Processor Macros `$name=value`. Unknown macro expands empty with deduplicated `Unknown macro '$name'.` warning. `|` in custom header/footer text becomes newline.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)
Sources: `src/CutSense.Core/Model/Machining.cs` (`PostProcessorMacros`)

### [X] Macro catalogue values
Sections `$header $footer $mops $blocks`; `$comment $endcomment $date` (injected now) `$cbfile.header $cbfile.footer $cbfile.name`; actions `$clearance $check(x,y,z) $cuttercomp(off|L|R) $distancemode $endrewind $repeat $stop $units $velocitymode $workplane $arccentermode $xmode`; spindle `$spindle` modal on change unless explicit direction, `$s`; tool `$toolchange $toolchange(first) $tooltable $post.toolchange`; current values `$part.name $move.x $move.y $move.z $arc.i $arc.j $arc.k $arc.radius $arc.start $arc.sweep $arc.end`; stock `$stock.xsize/$stock.width/$stock.xoffset` and Y/Z aliases incl. negative-offset forms, `$stock_z = SizeZ - Surface`; tool `$tool.index $tool.name $tool.comment $tool.diameter $tool.length $tool.profile $tool.radius $tool.veeangle` (radius = diameter/2 for BallNose/BullNose else 0, name fallback `T<n>`); MOP `$mop.clearanceplane $mop.cutfeedrate $mop.plungefeedrate $mop.depthincrement $mop.stocksurface $mop.targetdepth $mop.dwell $mop.holediameter $mop.peckdistance $mop.retractheight $mop.first.x/y/z $mop.header $mop.footer $mop.name $mop.tag`.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)

### [X] Shipped posts
`Generic` default, `Mach3`, `LinuxCNC`, `Fanuc`, `Lathe`, `RotaryX`, `RotaryY`, `Mach3-Simulator` shipped. Lathe post converts drawing moves to lathe X/Z with `$xmode`; Fanuc uses uppercase/line numbers/program-number macros; simulator post emits stock macros.
Sources: `src/CutSense.Core/Post/DefaultPosts.cs` (`Shipped`)

### [P] Named turn post variants
Description: `Mach3-Turn`, `Mach3-Turn-CV`, `LinuxCNC-Turn` sample posts by legacy names.
Acceptance: Each named turn post installs in system folder and produces valid lathe gcode.
Reason: Postponed — no posts under those names delivered; single shipped `Lathe` post delivered above.

### [P] Post-build command and args
Description: Post-Build Command/Args run external program after file written; args recognise `{$outfile}` and `{$cbfile.name}`, quotes protect spaces.
Acceptance: Command copying output produces copy after posting; failing command reported in message window.
Reason: Postponed — no post-build command/args delivered; external simulator hook in [output.md](output.md) depends on this.

### [X] Rotary wrapping core
With `Rotary Wrap=true` and MOP Stock Surface > 0, radius = Stock Surface. Unrolled coordinate (Y for spin X, X for spin Y) converted to angle `coord/radius*180/PI` on Rotary Axis letter; that linear register omitted; Z unchanged; arcs flattened to lines. Shipped `RotaryX` spin X axis A, `RotaryY` spin Y axis B.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`Produce`)
Sources: `src/CutSense.Core/Post/DefaultPosts.cs` (`Shipped`)

### [ ] Rotary wrapping gaps
Description: Drill canned cycles and Script moves not wrapped; `2*PI*radius` width limit not checked; long lines interpolated linearly in angle without subdivision.
Acceptance: Wrapped drill/script moves emit rotary angles; move wider than circumference warns; long line subdivided so rotary interpolation stays within tolerance.
