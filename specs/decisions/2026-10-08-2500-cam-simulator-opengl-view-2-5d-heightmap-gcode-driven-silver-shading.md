# Decision Summary: CAM simulator with OpenGL view and 2.5D heightmap

Date: 2026-10-08

## Context

Users want a silver stock block showing the cut embossed, rotatable freely and about axes, animated from the gcode. The CAD viewport is CPU-drawn (Avalonia custom drawing). See [cam-simulator.md](../implemented/cam-simulator.md).

## Changes Made

- Simulation runs on a 2.5D heightmap (one Z per cell) driven by the interpreted post-processed gcode.
- The simulator view is an Avalonia `OpenGlControlBase` with an orthographic quaternion orbit camera; the CAD viewport is unchanged.

## Decisions And Rationale

- **Gcode as source:** shows what the machine will actually run (post, cycles, tool changes), not the MOP toolpaths.
- **Heightmap:** simple, fast and robust for 3-axis work and gives the embossed look; tradeoff: no undercuts, lathe or rotary.
- **OpenGL for the simulator only:** free rotation of a mesh of about a million cells needs the GPU; keeping the CAD viewport CPU-drawn avoids porting it. Tradeoff: a second rendering path and unsafe code for buffer upload.
- **Step back recomputes from the start:** avoids storing per-step history; cost grows with program length.
