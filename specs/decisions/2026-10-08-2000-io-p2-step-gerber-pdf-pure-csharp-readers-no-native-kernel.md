# Decision Summary: P2 readers and printing in pure C#

Date: 2026-10-08

## Context
P2 needs STEP, Gerber/Excellon import and printing. The design left the geometry kernel and print path open. The project targets a single .NET 10 app that runs without native libraries beyond Avalonia/SkiaSharp.

## Changes Made
`StepFiles` parses STEP and triangulates planar, cylindrical and conical faces itself. `GerberFiles` reads RS-274X and Excellon into layers. `PrintPdf` writes a one-page A4 PDF that the system viewer prints.

## Decisions And Rationale
- No OpenCascade: avoids a large native dependency and packaging cost; tradeoff is that sphere, torus and B-spline faces are skipped with a warning.
- Gerber trace outlines reuse Clipper (already used for 2D offsets) for the flatten/union options.
- Printing delegates the print dialog to the system PDF viewer: smallest change; tradeoff is no in-app preview or scale controls.
See [io-p2-formats.md](../implemented/io-p2-formats.md) and [io-formats.md](../design/io-formats.md).
