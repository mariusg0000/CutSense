# CAM NC File operation and back plotting

WHAT: NC File MOP includes external gcode file in output and displays its toolpaths; Toolpath To Geometry converts displayed toolpaths to drawing geometry.
HOW: Basic gcode interpreter parses G0, G1, G2, G3 and modal state into toolpath moves for display; file text stored verbatim and written by post instead of moves. Common MOP model: [operations-common.md](operations-common.md); output: [../gcode/output.md](../gcode/output.md); post: [../gcode/postprocessor.md](../gcode/postprocessor.md). Same interpreter, with canned-cycle expansion, feeds simulator: [simulator.md](simulator.md).

## Scope

- NC File MOP displays external gcode and includes it verbatim in drawing gcode output.
- Subroutines, macros, variables and canned cycles are not interpreted for display in default parse; such lines pass through in output, not drawn. Simulator parse expands canned cycles only: [simulator.md](simulator.md).

## Constraints

- First unrecognised line reported once as warning with line number; line not drawn. Known harmless words ignored.
- G18/G19 work planes, variables, subroutines, macros: not drawn. G20/G21 units words ignored, coordinates not rescaled.
- Source path stored absolute.
- NC File MOP not based on drawing objects; generator reads source file only.

## Requirements

### [X] Open gcode file as new drawing with NC File MOP
File Open dispatch by extension `.nc`, `.ngc`, `.txt`, `.tap`, `.gcode` (mesh check first, so mesh `.txt` wins) opens new drawing holding one NC File MOP; toolpath generated for display. Machining command NC File... adds NC File MOP to current drawing.
Sources: `src/CutSense.App/MainWindow.Files.cs` (`OpenGcode`); `src/CutSense.App/MainWindow.Files.cs` (`AddNcFile`); `src/CutSense.Core/Session/Workspace.cs` (`AddNcFileMop`)

### [ ] Drag-drop opening and double-click source editing
Description: Gcode file dragged onto drawing view opens as NC File MOP. Double-clicking NC File MOP opens source file in configured gcode editor.
Acceptance: Dropping `.nc` file shows its toolpath in view without File Open. Double-clicking MOP opens source file in configured editor.

### [X] Edit source file context command
MOP context command Edit source file, NC File MOP only, opens source file in configured gcode editor.
Sources: `src/CutSense.App/MainWindow.Tree.cs` (`FillMopMenu`); `src/CutSense.App/MainWindow.Tools.cs` (`OpenExternal`)

### [X] NC File MOP properties
Source File; Arc Center Mode Absolute or Relative (schema default Relative) for I/J of G2/G3; Distance Mode Absolute or Relative (schema default Absolute) for X/Y/Z. Shared MOP properties filtered to NC File type by MOP schema. Changing options requires toolpath regeneration to take effect.
Sources: `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`); `src/CutSense.Core/Session/PropertyRows.cs` (`MopRows`); `src/CutSense.Core/Cam/NcFileGenerator.cs` (`NcFileGenerator`)

### [X] Basic gcode interpreter for display
Modal G0, G1, G2, G3 moves; centre form I/J or R form (R sign selects minor or major arc), helical Z carried on arc end; G90/G91 distance mode, G90.1/G91.1 arc centre mode seeded by MOP options and overridden by file; comments in parentheses and after `;`. Tool starts at origin.
Sources: `src/CutSense.Core/Cam/NcInterpreter.cs` (`NcInterpreter`)

### [X] Verbatim inclusion in gcode output
File read at every generation, so later edits included without re-opening. Text written at MOP position, in Part order, between Custom MOP Header and Footer; post writes verbatim text instead of interpreted moves. Missing source file: `Error:` warning, producer skips MOP, no output for MOP.
Sources: `src/CutSense.Core/Cam/NcFileGenerator.cs` (`NcFileGenerator`); `src/CutSense.Core/Cam/Toolpath.cs` (`Toolpath`); `src/CutSense.Core/Post/GcodePost.cs` (`GcodePost`); `src/CutSense.Core/Post/GcodeProducer.cs` (`GcodeProducer`)

### [X] Toolpath To Geometry
Context command on any MOP with generated toolpath converts feed moves to polylines in active layer, one undo step: consecutive Line and Arc moves form one polyline, arc bulge `tan(sweep/4)`, rapids, drills and gaps end polyline, path ending at start closed, Z kept per point. Result editable, usable as MOP source, exportable to DXF: [../io/io.md](../io/io.md), [../cad/entities.md](../cad/entities.md).
Sources: `src/CutSense.Core/Cam/ToolpathGeometry.cs` (`ToolpathGeometry`); `src/CutSense.Core/Session/Workspace.cs` (`ToolpathToGeometry`); `src/CutSense.App/MainWindow.Tree.cs` (`FillMopMenu`)
