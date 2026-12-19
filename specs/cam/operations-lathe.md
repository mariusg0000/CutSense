# CAM operations: Lathe

WHAT: Lathe (turning) operation machines open profile line by roughing passes and following cut; shipped Lathe post writes lathe X and Z. Experimental.
HOW: Profile drawn in XY as seen from front of lathe (turning +X along drawing -Y, turning +Z along drawing +X); generator keeps moves in drawing coordinates, post converts to lathe X radius or diameter and Z. Common MOP model: [operations-common.md](operations-common.md); post: [../gcode/postprocessor.md](../gcode/postprocessor.md).

## Scope

- Profile turning only: roughing and finishing (following cut).
- Out of scope: facing, boring, threading, full lathe tool shape; only tool nose radius modelled, via tool diameter.
- Delivered in built-in MOP types, flagged experimental in command label.

## Constraints

- Draw only line to be cut, as open polyline or line. Do not draw closed shapes, mirrored copy about turning axis, or lines along turning axis; they would be cut.
- Draw part allowing for tool size and shape, because only nose radius modelled.
- Following cut offsets profile radially, not along profile normals; on steep flanks stock left differs slightly from Roughing Clearance value.
- Stock displayed as rectangular block; cylindrical stock not supported in display.
- Lathe generator flattens arcs to lines; no arcs reach post.
- Lathe gcode must be simulated or air-cut before use on machine.

## Requirements

### [X] Drawing lathe profile and axis convention
Radius equals Machining Origin Y minus drawn Y; axis point is Part Machining Origin, else Machining Machining Origin, set on rotation axis at lathe Z=0. Profile may be drawn anywhere. Open polyline or line sources only by convention above.
Sources: `src/CutSense.Core/Cam/LatheGenerator.cs` (`LatheGenerator`)

### [X] Lathe command, insert defaults and warnings
Machining command Lathe (experimental) inserts Lathe MOP for selected drawing objects; notice and no MOP when nothing selected. Insert sets Work Plane XZ. Initial tool: preset tool kept if Lathe-profile, else first Lathe-profile library tool. Generator warns when Work Plane is not XZ and when Clearance Plane not above Stock Surface.
Sources: `src/CutSense.App/MainWindow.Commands.cs` (`AddMop`); `src/CutSense.Core/Session/Workspace.cs` (`AddMop`); `src/CutSense.Core/Session/Workspace.cs` (`ChooseInitialTool`); `src/CutSense.Core/Model/Tools.cs` (`ToolFilter`); `src/CutSense.Core/Cam/LatheGenerator.cs` (`LatheGenerator`)

### [X] Lathe properties
Clearance Plane, safe X expressed as radius; Stock Surface, X offset radius at which machining starts, explicit or Auto; Depth Increment, radial distance between roughing passes; Lathe Cut Direction Right Hand (+Z toward -Z) or Left Hand (-Z toward +Z); Lathe Lead In Length and Lathe Lead Out Length, 45 degree moves, 0 disables; Roughing/Finishing; Roughing Clearance, stock left, negative oversizes; Work Plane XZ. Tool Diameter equals twice tool nose radius; post derives tool radius from diameter. Shared MOP properties filtered to Lathe type by MOP schema: [operations-common.md](operations-common.md).
Sources: `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`); `src/CutSense.Core/Cam/LatheGenerator.cs` (`LatheGenerator`); `src/CutSense.Core/Session/MopHelp.cs` (`MopHelp`)

### [X] Roughing and finishing cuts
Roughing: straight passes at each Depth Increment below Stock Surface, down to profile radius plus Roughing Clearance, over axial intervals where profile lies below pass radius; then single following cut at profile radius plus Roughing Clearance. Finishing: only following cut. Roughing with Depth Increment 0: warning, only following cut. Right Hand orients profile toward decreasing Z, Left Hand toward increasing Z.
Sources: `src/CutSense.Core/Cam/LatheGenerator.cs` (`LatheGenerator`)

### [X] Lead in and lead out moves
45 degree lead in before following cut and back-away lead out after it, lengths from Lathe Lead In/Out Length; 0 disables each. Roughing passes get no lead moves.
Sources: `src/CutSense.Core/Cam/LatheGenerator.cs` (`LatheGenerator`)

### [X] Stock Surface Auto for lathe
With no own or preset Stock Surface value and stock defined (Part stock else Machining stock), Auto Stock Surface for Lathe MOP resolves to half stock Y size. Size stock Y as diameter; set other stock sizes for length along lathe Z and clearance display block by convention above.
Sources: `src/CutSense.Core/Model/MopContext.cs` (`Auto`); `src/CutSense.Core/Model/MopContext.cs` (`Stock`)

### [X] Lathe post coordinate conversion
Single shipped Lathe post, default Lathe X Mode Diameter: X equals radius times 2 in Diameter mode, radius in Radius mode; Z equals distance along axis from origin; no Y written. `{$xmode}` writes X Mode Diameter or X Mode Radius code (G7/G8 in shipped Lathe post). `{$clearance}` for Lathe MOP moves X at scaled Clearance Plane, following MOP type, no separate clearance axis setting. Post options and macros: [../gcode/postprocessor.md](../gcode/postprocessor.md).
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`ToMachine`); `src/CutSense.Core/Post/GcodePost.cs` (`Clearance`); `src/CutSense.Core/Post/DefaultPosts.cs` (`DefaultPosts`)

### [X] Lathe Tool Radius Offset post option
False: toolpath written at tool radius centre. True: X offset by minus tool radius, Z offset by minus tool radius for Right Hand cuts or plus tool radius for Left Hand cuts.
Sources: `src/CutSense.Core/Post/GcodePost.cs` (`ToMachine`); `src/CutSense.Core/Post/DefaultPosts.cs` (`DefaultPosts`)

### [X] Tool comment macro for tool change
Library tool Comment property persisted per tool; `{$tool.comment}` in post tool change section expands to comment of resolved tool, usable for simulator tool-geometry comment lines. Tool data and libraries: [styles-libraries.md](styles-libraries.md); macro mechanism: [../gcode/postprocessor.md](../gcode/postprocessor.md).
Sources: `src/CutSense.Core/Model/Tools.cs` (`Tool`); `src/CutSense.Core/Post/GcodePost.cs` (`ToolValue`); `src/CutSense.Core/Io/LibraryFiles.cs` (`LibraryFiles`)

### [ ] Lathe arcs reach post, with Arc Output and Invert Arcs options
Description: Lathe generator keeps profile arcs as arcs to post instead of flattening. Lathe post Arc Output Normal writes G2/G3, Convert To Lines writes lines at Arc To Lines Tolerance. Invert Arcs option writes CW arcs as CCW and vice versa, for front-face work.
Acceptance: Profile with arc posted with Arc Output Normal contains G2/G3; Convert To Lines contains only line moves; Invert Arcs on swaps G2 and G3.

### [ ] Shipped Lathe-mm tool library
Description: Sample tool library Lathe-mm shipped with Lathe-profile tool whose diameter is twice nose radius and Comment carrying simulator tool-geometry text, so inserting Lathe MOP on fresh installation selects Lathe tool by default. Currently shipped Default libraries contain no Lathe-profile tool.
Acceptance: Fresh installation, insert Lathe MOP: tool number points to Lathe-profile tool from Lathe-mm; `{$tool.comment}` expands to its library comment.
