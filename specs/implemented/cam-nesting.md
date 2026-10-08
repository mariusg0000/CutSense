# CAM nesting

WHAT: A Part can repeat all its MOPs at several table positions (Grid, Iso Grid, Manual, Point List) with a gcode order setting; the gcode holds every copy in full.
HOW: `Part.Nesting` holds the settings; `GcodeProducer` generates each MOP once, then `NestPlacement` computes the copy offsets from the extent of the Part's toolpaths and replicates translated toolpaths in the chosen order. Specification: [cam-nesting.md](../design/cam-nesting.md).

## Scope

Delivered: Nesting settings in the Part Inspector (Nest Method, Rows, Columns, Nest Spacing, Grid Order with eight values, Grid Alternate, Point List ID, Nest GCode Order, Nesting Items), file persistence, gcode output of the copies, dotted outlines with a red triangle per copy in the top view (Show Nests), and the Part context command Nest to point list.

## Behavior and Contracts

- Extent: XY box of the cutting moves (lines, arcs, drill holes) of the Part's MOPs that were generated; Spacing is added to it, so it is the gap between outermost toolpaths. Disabled MOPs are left out.
- Grid and Iso Grid include the original at offset (0,0); Manual (Nesting Items, `x,y` per line) and Point List (offsets of the point list entity) output only their copies. An empty result falls back to the original alone.
- Gcode order: Auto groups consecutive MOPs with the same tool number (one pass of all copies per group), Nest Each MOP, All MOPs Per Copy. The post processor already writes a tool change only when the tool differs.
- NC File MOPs are not translated: their text is output once at its place in the order.
- Rotary use needs no special code: point list of zero offsets plus a rotation block in the Custom MOP Footer of the last MOP, which is written for every copy.
- The time estimate in the message window stays that of one copy (nesting is applied only in the producer).

## Integration and Constraints

- Known gaps: copies cannot be dragged in the view and the original's marker cannot be moved; outlines show for all nested Parts, not only the selected one; Nesting Items are edited as text, without Add, Delete and arrow buttons; the nest coordinates are offsets, not tied to the Machining Origin cross.

## References

- `src/CutSense.Core/Model/Nesting.cs`, `Cam/NestPlacement.cs`, `Post/GcodeProducer.cs` (Nest), `Io/MachiningJson.cs`, `Session/PropertyRows.cs` (NestingRows), `Session/Workspace.cs` (NestLayout, NestToPointList); `src/CutSense.App/ViewportControl.cs` (AddNests), `MainWindow.Tree.cs`
- Tests: `NestingTests.cs`
