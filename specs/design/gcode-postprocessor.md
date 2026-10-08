# Post processor system

WHAT: Defines the user-configurable post processor: its file, sections, code definitions, options, macro language, line numbering, rotary wrapping, post-build hook, and management commands.
HOW: A post processor is a text definition made of sections. Each section is literal text plus `{$macro}` references that the generator evaluates while writing gcode. Modal macros (`$_x`) write a value only when it changed. The generator tracks the machine state (registers) by parsing its own output, so modal behaviour is exact. The pipeline around it is in [gcode-output.md](gcode-output.md).

## Scope

Post processor structure, macros, and management. The file format is a CutSense-owned text format (proposed in [platform-architecture.md](platform-architecture.md)), extension `.campp`; CutSense does not load the reference product's post processor files. Shipped samples (P1): generic (default), Mach3, LinuxCNC, Fanuc-style, Mach3 with simulator stock macros; (P3): Mach3-Turn, Mach3-Turn-CV, LinuxCNC-Turn, RotaryX, RotaryY.

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [gcode-output.md](../implemented/gcode-output.md)

## Requirements

### [ ] Management

**Description:** (P1) System tab - Post Processors lists definitions (stored in the `post` folder of the system folder). Commands: New, Copy, Paste, Rename, Delete; **Set As Default** (marked by a green arrow; used when a drawing names none); Tools - **Reload Post Processors** after files were added or changed outside the application. To install a downloaded post processor: copy the file into the post folder (Tools - Browse System Folder opens it) and reload. A drawing selects one through the **Post Processor** Machining option and passes parameters with **Post Processor Macros** (`$name=value` lines) ([gcode-output.md](gcode-output.md)). Advanced property view shows all sections.

**Acceptance:** copying a post processor, renaming it and selecting it in a drawing changes the generated gcode accordingly; an externally added file appears after Reload.

### [ ] Main sections

**Description:** (P1) The (Main) group:
- **Post File:** overall structure; normally `{$header}`, `{$mops}`, `{$footer}` and literal lines such as `%` and program number `O{$o}`.
- **Header:** text of `{$header}`, for example comments with file name and date, tool table, simulator hints, units, distance mode, velocity mode, cutter comp off, first tool change, a work offset and the clearance move.
- **Footer:** text of `{$footer}`, for example clearance move, home move, spindle off, end/rewind.
- **MOP:** text of one item of `{$mops}`, repeated for every enabled MOP: comment with MOP name, tool change, velocity mode, work plane, MOP header, spindle, speed `{$s}`, `{$blocks}` (the moves), MOP footer.
- **Start Cut:** text emitted when a feed move starts below the stock surface (for plasma or laser power on).
- **End Cut:** text emitted when a rapid occurs, or a feed move at or above the stock surface (power off). To switch a laser off over holding tabs use square tabs high enough to rise above the stock surface (P3).
- **Post Processor Macros:** default values for custom macros; the drawing's Post Processor Macros override them.

**Acceptance:** a Post File of `% O{$o} {$header} {$mops} {$footer} %` with `$o=1234` gives `O1234` on the second line; Start Cut fires once per cut entering the stock.

### [ ] Tool sections

**Description:** (P1)
- **Tool Table Item:** format of one entry of `{$tooltable}`, for example `{$comment} T{$tool.index} : {$tool.diameter} {$endcomment}`.
- **Tool Change:** format of `{$toolchange}`, for example clearance move, comment, `T{$tool.index} M6`. A library tool's **Tool Change** text overrides it for that tool ([cam-styles-libraries.md](cam-styles-libraries.md)); `{$post.toolchange}` inside it inserts the post processor's own definition.

**Acceptance:** with tools 1 and 3 used, `{$tooltable}` lists exactly those; a tool with its own Tool Change text uses it.

### [ ] Code definition sections

**Description:** (P1) Sections define the text of codes, so zero padding or alternates can be chosen:
- **G Codes:** G0, G1, G2, G3, G81, G82, G83; **Arc Center Absolute** (typically G90.1) and **Arc Center Incremental** (typically G91.1), used by `{$arccentermode}` in the MOP header depending on the Arc Center Mode (chosen behaviour: Absolute section = absolute-centre code, Incremental section = incremental-centre code); **Canned Cycle Start** (typically G98) and **Canned Cycle End** (typically G80); **Cutter Comp Off / Left / Right** (G40, G41, G42); **Distance Absolute / Incremental** (G90, G91; incremental is not supported in output); **Units (Inches) / (Metric)** (G20, G21); **Velocity Mode - ExactStop / Constant Velocity** (G61, G64); **Workplane XY / XZ / YZ** (G17, G18, G19); **X Mode Diameter / X Mode Radius** (for lathe, for example G7, G8) (P3).
- **M Codes:** End Rewind (M30), Repeat (M47), Spindle CW / CCW / Off (M3, M4, M5), Stop (M0).
- **Moves:** Rapid, Feed Move, Arc CW, Arc CCW as formatted line templates, for example `{$g0} {$_f} {$_x} {$_y} {$_z} {$_a} {$_b} {$_c}` and arcs with `{$i} {$j}`. A leading underscore marks a modal value.
- **Canned Cycles:** Drill (`{$g81} {$_x} {$_y} {$_z} {$_r} {$_f}`), Drill Dwell (`{$g82} ... {$p}`), Drill Peck (`{$g83} ... {$p} {$_q}`).

**Acceptance:** two successive feed moves with the same F write F only once with `$_f`; with `$f` it is written every time.

### [ ] Options

**Description:** (P1 unless stated)
- **Arc Output:** Normal, **Convert To Lines** (small line moves), **Helix Convert To Lines** (only arcs with varying Z). **Arc To Lines Tolerance:** maximum error when converting arcs to lines.
- **Arc Center Mode:** as in [gcode-output.md](gcode-output.md): Default (Incremental C-P1), Absolute, Incremental C-P1, P1-C, C-P2, P2-C. The Machining value Default defers to this.
- **Clearance Plane Axis:** axis of clearance moves; Z normally, X or Z for lathe.
- **Comment** and **End Comment:** start and end text of a comment, for example `(` and `)`, or `;` and nothing.
- **End Of Line:** line terminator; `\r` and `\n` escapes allowed.
- **Invert Arcs:** only for XZ (G18) arcs: false for milling; true for most lathes whose arc direction is defined relative to an up direction in a left-handed system.
- **Minimum Arc Length:** arcs shorter than this become G1 (useful for controllers where tiny arcs produce dimples); example 1e-4.
- **Maximum Arc Radius:** arcs with a larger radius become G1; example 1e6.
- **Number Format:** pattern for numbers; `#` optional digit, `0` always shown digit. Coordinates equal after formatting generate no move (for example 1.234 to 1.233 with `#.#0`).
- **Rapid Down To Clearance:** true uses a rapid down to the clearance plane when Z is above it; false keeps the current Z.
- **Suppress Parser Errors:** hides errors from the internal parse of the generated gcode, for non-standard dialects.
- **Upper Case:** converts all written text to upper case (Fanuc-style controllers).
- **Lathe:** **Lathe Tool Radius Offset**, **Lathe X Mode** (P3), see [cam-operations-lathe.md](cam-operations-lathe.md).

**Acceptance:** Arc Output Convert To Lines with tolerance 0.01 writes only G1 moves within 0.01 of the arc; Upper Case writes `G1 X1.0` for `g1 x1.0`.

### [ ] Line numbering

**Description:** (P1) Properties: **Add Line Numbers** (true inserts), **Line Number Format** (`0` placeholder forces a digit, `#` gives digit or space), **Line Number Increment**, **Line Number Prefix** (typically `N`), **Line Number Skip** (lines whose first non-blank character is in this list get no number, for example comments and `%`), **Line Number Space After** (a space after the number), **Line Number Start**.

**Acceptance:** prefix N, start 10, increment 10, format 0000 gives `N0010`, `N0020`; comment lines are skipped when `(` is in the skip list.

### [ ] Post build

**Description:** (P3) **Post-Build Command** and **Post-Build Command Args** run an external program after the file is written. Args recognise `{$outfile}` (path of the raw output) and `{$cbfile.name}` (drawing name); quotes protect paths with spaces. Example: command a line-number tool, args `"{$outfile}" "{$outfile}.out"`.

**Acceptance:** a command that copies the file produces the copy after posting; a failing command is reported in the message window.

### [~] Rotary

**Description:** (P3) Group Rotary: **Axis Of Spin** (axis about which the stock is rotated), **Rotary Axis** (letter of the 4th axis), **Rotary Wrap** (true converts all toolpaths to lines only and wraps them around the rotary axis). The radius comes from each MOP's Stock Surface; the toolpath width must not exceed 2 x PI x stock surface. The post processor should omit the axis register of the unused linear axis (for example no X when spinning about Y). Shipped examples: RotaryX and RotaryY.

**Acceptance:** a straight line along the unrolled direction becomes a line with the rotary axis angle changing proportionally to arc length / radius.

### [ ] Macro language

**Description:** (P1) Macros are written `{$name}` in sections (and `$name` in custom text of MOP and file headers, and in Custom Script of drills). Values: from the generator, from the Post Processor Macros, or defaults. Registers (`$x`, `$y`, `$z`, `$a`, `$b`, `$c`, `$i`, `$j`, `$f`, `$r`, `$p`, `$q`) output the register letter and the value, for example `X1.23`; with an underscore prefix they are modal. `$xneg` ... gives the reversed sign, `$xabs` ... the absolute value. Macro catalogue:

| Macro | Result |
|-------|--------|
| `$arc.i`, `$arc.j`, `$arc.k` | I, J or K value of the current arc, without the letter |
| `$arc.radius` | radius of the arc; positive for sweeps 0 to 180 degrees, negative above 180 to 360 |
| `$arc.start`, `$arc.sweep`, `$arc.end` | angles in degrees (0 along +X, CCW sweep positive, CW negative) |
| `$arccentermode` | Arc Center Absolute or Incremental code of the active mode |
| `$blocks` | all move blocks of the current MOP |
| `$comment`, `$endcomment` | comment start and end text |
| `$cbfile.header`, `$cbfile.footer`, `$cbfile.name` | the Custom File Header and Footer and the drawing Name |
| `$check(x,y,z)` | inserts moves to reach x,y,z if the tool is elsewhere, via the clearance plane and plunge feeds |
| `$clearance` | rapid to the clearance plane |
| `$cuttercomp(off\|L\|R)` | cutter comp code (CutSense does not compute compensation) |
| `$date` | current date and time stamp |
| `$distancemode` | distance mode code (always absolute) |
| `$endrewind`, `$repeat`, `$stop` | codes of the respective M code sections |
| `$header`, `$footer`, `$mops` | evaluation of the sections |
| `$g0 $g1 $g2 $g3 $g81 $g82 $g83` and `$_g...` | G code text from the definitions, always or modal |
| `$mop.clearanceplane`, `$mop.cutfeedrate`, `$mop.depthincrement`, `$mop.plungefeedrate`, `$mop.stocksurface`, `$mop.targetdepth` | values of the current MOP (feed values without `F`) |
| `$mop.dwell`, `$mop.holediameter`, `$mop.peckdistance`, `$mop.retractheight` | drill MOP values |
| `$mop.first.x`, `$mop.first.y`, `$mop.first.z` | first toolpath point of the MOP (for moving after a tool change) |
| `$mop.header`, `$mop.footer`, `$mop.name`, `$mop.tag` | text properties of the current MOP |
| `$move.x`, `$move.y`, `$move.z` | register value of the current move without the letter |
| `$part.name` | current Part name |
| `$post.toolchange` | the post processor tool change |
| `$s` | Spindle Speed of the MOP |
| `$set(reg,value)` | sets a register without output (x y z a b c f p q r); value `NaN` makes it undefined; for controller-side tool changes |
| `$spindle`, `$spindle(off\|cw\|ccw)` | spindle code from the MOP's Spindle Direction (written only on change) or explicit |
| `$stock.xsize`, `$stock.width`, `$stock_width` | stock X size |
| `$stock.ysize`, `$stock.length`, `$stock_length` | stock Y size |
| `$stock.zsize`, `$stock.height`, `$stock_height` | stock Z size |
| `$stock.xoffset`, `$stock.yoffset` | stock lower-left corner X and Y |
| `$-stock.xoffset`, `$stock_x`, `$-stock.yoffset`, `$stock_y` | the same with reversed sign |
| `$stock_z` | minus the Z of the stock's lower-left corner, that is Stock Size Z minus Stock Surface (12.7 for a 12.7 thick block with its top at Z=0) |
| `$tool.comment`, `$tool.diameter`, `$tool.index`, `$tool.length`, `$tool.name`, `$tool.profile`, `$tool.radius`, `$tool.veeangle` | current tool values; diameter is undefined before the first tool change (use `$toolchange(first)` in the header); radius from the MOP's tool profile (0 for end mills, half the diameter for bull nose); name falls back to `T<number>` |
| `$toolchange`, `$toolchange(first)`, `$tooltable` | tool change (nothing if unchanged), first tool change, and the tool table |
| `$units`, `$velocitymode`, `$workplane` | codes from the respective sections |
| `$lathexmode` | X mode diameter or radius code (P3) |

**Acceptance:** each macro in the table expands as described in a generated test file; an unknown macro is reported and expands to nothing.

## Open Questions

- The reference describes `$stock_z` only as "minus Z of the lower-left corner"; CutSense defines it as Stock Size Z minus Stock Surface, matching the reference example (thickness 12.7 gives 12.7).
- Incremental distance mode is not supported by the reference output; kept out of scope.
