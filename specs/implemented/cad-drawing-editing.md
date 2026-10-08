# CAD drawing and editing

WHAT: Entities, drawing tools, edit commands and point list generators available in the P1 application.
HOW: Entity classes and commands are in Core (`Model/Entities.cs`, `Session/DrawTools.cs`, `EditCommands.cs`, `PointCommands.cs`); the App maps menu commands, dialogs and mouse tools onto them. Each command is one `ChangeSet`.

## Scope

P1 delivered: Polyline, Line, Circle, Arc, Ellipse, Spline, Rectangle, Text, Point list, Region entities; mouse drawing (drawing tools stay active until Select); transforms (move, rotate, resize, align, mirror, array, polar array, matrix), shape operations (explode, join, offset, open offset, union/subtract/intersect, trim, fillet, intersection points, break), polyline edits (reverse, clean, break at points, set start, arc fit, remove overlaps), conversions to Region and Polylines, measure and extremas.
Not delivered: Shift+drag freehand move, surfaces, bitmaps, script entities.

## Behavior and Contracts

- Text is converted to outlines with SkiaSharp glyph paths (system fonts); `TextOutline.DefaultFont` and `CurveTolerance` come from options.
- Boolean and offset operations use Clipper2.
- Point list generators (`PointCommands`): Divide (closed shapes: n points, open: n+1), Step Around, Fill, Offset Fill (alternate rows shifted by half a step, row spacing step x sqrt(3)/2), Centers, Extents. Fill uses the even-odd rule, so holes stay empty. Each result is one PointListEntity, selected after creation; errors surface as messages.

## References

- `src/CutSense.Core/Model/Entities.cs`, `TextOutline.cs`, `src/CutSense.Core/Session/EditCommands.cs`, `PointCommands.cs`, `src/CutSense.App/MainWindow.Edit.cs`, `MainWindow.Tree.cs`
- Design: [cad-entities.md](../design/cad-entities.md), [cad-editing.md](../design/cad-editing.md)
- Decisions: [text outlines](../decisions/2026-10-08-0900-cad-text-skiasharp-outlines-glyphs-fonts-curves-clipper.md)
