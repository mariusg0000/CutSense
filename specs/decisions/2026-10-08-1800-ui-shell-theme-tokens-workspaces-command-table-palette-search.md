# Decision Summary: UI shell with theme tokens and task workspaces

Date: 2026-10-08

## Context

The first window (ten long menus, one clipped row of text buttons, fixed tree and grid, fixed message list) buried frequent commands and left little room for the view. The user asked for a modern, ergonomic redesign with three themes (Dark, Warm, Cool) and freedom to change menus and positions.

## Changes Made

- Colours became semantic tokens with one value set per theme in Core (`Palette`); the UI binds to tokens only and swaps them at runtime.
- Commands are grouped in three task workspaces (Design, Machining, Output) fed by one command table; Ctrl+K search, menu and shortcuts read the same table.
- Panels moved to an activity rail, a contextual Inspector, a segmented status bar and floating view overlays; messages got toasts and a badge; dialogs share one frame.
- See [ui-shell.md](../implemented/ui-shell.md).

## Decisions And Rationale

- Tokens in Core, not in XAML: the contrast rules are unit-testable and the view and options overrides use the same source.
- The view background is dark in all themes: thin coloured geometry and toolpaths read best on a dark field.
- One command table with a required icon and workspace group: a command cannot be added without being reachable from the bar and the search, and shortcut duplicates fail at start-up.
- Code-built UI kept (no MVVM or XAML per panel), as before: smallest change, consistent with the existing App.
- Native window decorations kept; a custom title bar was not worth the platform risk.
