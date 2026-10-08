# Application UI and configuration

WHAT: The viewport, drawing/tool behaviour and the options system of the Avalonia app. The window layout (menus, toolbar, trees, grid, messages) was replaced by [ui-shell.md](ui-shell.md).
HOW: UI is built in code, no MVVM. The viewport is a custom-drawn Avalonia control. A shared `PropertyRow` model feeds the entity, MOP, options, style and tool grids. Options persist as `settings.json` in the system folder, found through a pointer file in the app-data folder.

## Scope

P1 delivered: viewport with views, snaps, grid, selection; tool-based drawing and editing; Drawing tab tree with context menu, F2 rename and MOP clipboard; System tab with libraries; Options window; units switch with a default prompt; gcode editing. Also delivered: toolpath direction arrows, current-toolpath highlight, start-point, origin and tab markers, MOP drag reordering, Shift+drag freehand move; shipped default styles carry tool diameter and depths. Not delivered: toolpath view filter extras (Z index, colours), check for new version, WorkerThreads.

## References

- `src/CutSense.App/`, `src/CutSense.Core/Session/Options.cs`, `PropertyRows.cs`
- Packaging: `publish.sh` (self-contained linux-x64 and win-x64 into `dist/`)
- Design: [ui-workspace.md](../design/ui-workspace.md), [ui-viewport.md](../design/ui-viewport.md), [config-system.md](../design/config-system.md)
- Decisions: [render](../decisions/2026-10-08-0900-ui-viewport-avalonia-custom-render-opengl-skia.md), [options](../decisions/2026-10-08-0900-config-options-pointer-file-settings-system-folder.md)
