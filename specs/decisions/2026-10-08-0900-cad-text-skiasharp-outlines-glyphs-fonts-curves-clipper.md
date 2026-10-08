# Decision Summary: Text outlines

Date: 2026-10-08

## Context
Text entities need outlines for extents, engraving, pocketing and V-carving; a font engine was not assigned in the design.

## Changes Made
`TextOutline` converts text to polylines from SkiaSharp glyph paths using system fonts, flattened by a configurable curve tolerance.

## Decisions And Rationale
SkiaSharp is MIT licensed, finds system fonts and is already an Avalonia dependency, so no new package is needed. See [cad-drawing-editing.md](../implemented/cad-drawing-editing.md).
