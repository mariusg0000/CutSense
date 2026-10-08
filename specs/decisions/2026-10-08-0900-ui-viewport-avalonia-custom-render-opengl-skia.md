# Decision Summary: Viewport rendering

Date: 2026-10-08

## Context
The platform design proposed OpenGL (Silk.NET). P1 needs 2D top view drawing, picking and toolpath display with Avalonia 12.

## Changes Made
The viewport is a custom-drawn Avalonia control using Avalonia drawing primitives, with a Core `ViewCamera` for projection. No OpenGL layer was added.

## Decisions And Rationale
Avalonia drawing is enough for P1 and avoids a native GL dependency and context handling (KISS). The camera is separate from the control, so a GL renderer can replace the drawing later for 3D (P2). See [ui-config-app.md](../implemented/ui-config-app.md).
