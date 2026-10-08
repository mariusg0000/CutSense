# CAM NC File and back plotting

WHAT: The NC File MOP shows an external gcode file as a toolpath and writes it verbatim into the gcode output; Toolpath To Geometry turns any displayed toolpath into polylines.
HOW: `NcInterpreter` converts G0, G1, G2 and G3 into `Toolpath` moves; `NcFileGenerator` also sets `Toolpath.VerbatimText`, which `GcodePost` writes instead of the moves. Specification: [cam-ncfile-backplot.md](../design/cam-ncfile-backplot.md).

## Scope

Delivered: NC File MOP (Source File, Arc Center Mode Relative/Absolute, Distance Mode Absolute/Relative), opening `.nc .ngc .txt .tap .gcode` as a new drawing with one NC File MOP (after the mesh check, so mesh `.txt` wins), Machining - NC File..., context commands Toolpath to geometry (all MOPs) and Edit source file.

## Behavior and Contracts

- Interpreter: modal G0-G3, G90/G91, G90.1/G91.1, X Y Z I J R (R sign selects minor or major arc), comments in parentheses and after `;`. The tool starts at the origin. Known harmless words are ignored; the first other G word or unusable arc is reported once as a warning with its line number and the line is not drawn.
- The file is read at every generation; a missing file gives an `Error:` warning and the producer skips the MOP. Custom MOP Header and Footer still wrap the text.
- Toolpath to geometry: consecutive feed moves become one polyline with bulges `tan(sweep/4)`; rapids end it; a path ending at its start is closed. One undo step, polylines go to the active layer.

## Integration and Constraints

- Known gaps: no drag-and-drop or double-click opening, G18/G19 planes, canned cycles, variables and subroutines are not drawn, G20/G21 do not rescale, the source path is stored absolute, all common MOP properties still appear in the Inspector.

## References

- `src/CutSense.Core/Cam/NcInterpreter.cs`, `NcFileGenerator.cs`, `ToolpathGeometry.cs`; `Post/GcodePost.cs` (VerbatimText); `Session/Workspace.cs` (AddNcFileMop, ToolpathToGeometry)
- Tests: `NcFileTests.cs`
