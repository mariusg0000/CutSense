# P2 import and print

WHAT: Delivered STEP, Gerber and Excellon import, and PDF printing.
HOW: Readers in `CutSense.Core/Io` are pure C# (no native kernel) and return a `Drawing` or surfaces; `MeshFiles` dispatches by extension. Printing writes a one-page A4 PDF that the system viewer prints.

## Scope

Delivered: STEP import, Gerber/Excellon import, print. Mesh import is in [cad-surface-bitmap.md](cad-surface-bitmap.md). Specification: [io-formats.md](../design/io-formats.md).

## Behavior and Contracts

- STEP: ADVANCED_FACE on plane, cylinder and cone are triangulated in (u,v) into one surface per shell; circle edges are sampled to the STEP Resolution option (chord deviation in drawing units, default 0.05); file length units are converted.
- Gerber (RS-274X): units, apertures C/R/O/P, D01-D03, G01/G02/G03, G36/G37 regions, LPD/LPC; Excellon: metric/inch tools and hits. One layer per file; drill hits become point lists per tool. Options Flatten, Subtract Layers, Union Layers, Union Traces (Clipper); a trace stays a centre line only with all four off.
- Print: top view of visible layers with layer colour and pen width, fit to margins, never enlarged, optional border. Options group Print: colour mode, border size, four margins, orientation, line width scale. File - Print (Ctrl+Shift+P) opens the temporary PDF.

## Integration and Constraints

- STEP skips sphere, torus and B-spline faces and does not read assembly placements or wire geometry (warning issued).
- Gerber macro apertures and G74 are skipped; Excellon slots and zero-suppression variants are not read.
- Print: no in-app preview, zoom, Printer Units or Setup; A4 only; no colour inversion against the screen background.

## References

- `src/CutSense.Core/Io/StepFiles.cs`, `GerberFiles.cs`, `PrintPdf.cs`, `MeshFiles.cs`; `src/CutSense.Core/Session/Options.cs`
- Design: [io-formats.md](../design/io-formats.md), [ui-viewport.md](../design/ui-viewport.md)
- Tests: `StepFilesTests.cs`, `GerberFilesTests.cs`, `PrintPdfTests.cs`
