# UI theme

WHAT: Defines the visual system of the application: the three selectable themes (Dark, Warm, Cool), semantic colour tokens, control styling, typography and density, icons, dialog conventions, and ergonomic rules shared by every window.
HOW: Every colour used by the UI and by the drawing view comes from a named semantic token of the active theme; controls get their look from shared styles, never from per-control colour literals. The layout that uses these styles is in [ui-workspace.md](ui-workspace.md); view rendering in [ui-viewport.md](ui-viewport.md); colour override options in [config-system.md](config-system.md).

## Scope

Look and feel of all application windows and the colours of the drawing view. Excluded: window layout and command placement ([ui-workspace.md](ui-workspace.md)), user-defined layer colours (document data, [document-model.md](document-model.md)).

Approval (document scope): specification approved 2026-10-08; implementation planned in `plan.md` (UI redesign, U1 to U7).

Rationale: the first UI used the default light toolkit theme next to a dark view, with about twenty hard-coded colours, so panels and view did not match and no theme could be applied consistently.

Implemented: [ui-shell.md](../implemented/ui-shell.md)

## Requirements

### [X] Themes

**Description:** (P1) Three themes, selected in the title bar theme switch or in Options (option **Theme**, values Dark, Warm, Cool; default Dark); a change applies immediately to every open window and the view, and is persisted. Character:
- **Dark:** neutral charcoal surfaces, light grey text, blue accent; near-black view background.
- **Warm:** light paper and sand surfaces, dark brown-grey text, amber-terracotta accent; warm dark view background (deep umber) so geometry colours stay readable.
- **Cool:** light blue-grey surfaces, slate text, teal-cyan accent; deep blue-slate view background.
Each theme sets the toolkit's light or dark base variant so built-in controls (scroll bars, pickers) match.

**Acceptance:** switching between the three themes changes panels, workspace bar, Inspector, dialogs, and view background without restart; the choice survives a restart.

Rationale: a dark theme for long sessions and dim workshops, and two light themes (warm and cool) for bright rooms and user preference; the view background stays dark in all themes because thin coloured geometry and toolpaths read best on a dark field.

### [X] Semantic colour tokens

**Description:** (P1) Each theme defines the same token set; UI code refers only to tokens:
- Surfaces: **Background** (window), **Surface** (panels), **SurfaceRaised** (bars, cards, section headers), **Overlay** (popups, floating view controls, HUD; slightly translucent over the view), **Border**, **Divider**.
- Text: **Text**, **TextMuted** (hints, inherited values, captions), **TextDisabled**, **TextOnAccent**.
- Interaction: **Accent**, **AccentHover**, **AccentPressed**, **AccentSubtle** (selection backgrounds, checked tool buttons), **Hover** (row and button hover background), **FocusRing**.
- Status: **Success**, **Warning**, **Error**, **Info**.
- View: **ViewBackground**, **ViewGrid**, **ViewGridMajor**, **ViewText**, **ViewSelection**, **ViewHover**, **ViewToolpathLine**, **ViewToolpathArc**, **ViewRapid**, **ViewCutWidth**, **ViewStock**, **ViewAxisX**, **ViewAxisY**, **ViewAxisZ**, **ViewMarker** (snap points, tabs, start markers).
Text tokens meet WCAG AA contrast (4.5:1 for Text and TextMuted on Surface and SurfaceRaised; 3:1 for icons, borders of input fields, and FocusRing).

**Acceptance:** a check over the three themes reports the contrast ratios above as met; no colour literal remains in UI code outside the theme definitions and user/document colours.

### [X] Control styling and density

**Description:** (P1) Shared styles for buttons (primary, secondary, subtle/icon), toggle buttons, text and number fields, drop-downs, check boxes, tabs, trees, lists, menus and context menus, tooltips, splitters, scroll bars, and section headers:
- Corner radius 6 px for buttons, fields and cards, 8 px for popups and dialogs; 1 px borders in Border.
- Spacing on a 4 px grid; panel padding 8 px; row height 28 px in trees, lists and the Inspector; minimum pointer target 28 x 28 px.
- States: hover (Hover background), pressed, checked (AccentSubtle with Accent icon), disabled (TextDisabled, no hover), and a visible 2 px FocusRing for keyboard focus.
- Splitters are 1 px Divider lines with a 6 px grab area that shows Accent on hover.
- Typography: the system UI font (Inter where available), 13 px body, 12 px captions and Inspector labels, 11 px workspace button labels, 14 px semibold panel titles; tabular (monospaced) digits for coordinates and numeric fields.
- Motion: hover and panel transitions at most 120 ms; none for view rendering.

**Acceptance:** every control kind listed above shows the hover, pressed, disabled, and focus states in each theme; tab navigation shows the focus ring on every interactive control.

### [X] Icons

**Description:** (P1) Every command in the workspace bars, the drawing palette, the view controls, the activity rail, Browser node types, and Inspector headers has a monochrome vector icon drawn in the current text or accent token, at 20 px in workspace bars and 16 px elsewhere. Icons come from an embedded set of path geometries (Material Design Icons, Apache-2.0, license notice shipped with the application); no runtime download. Icon-only buttons always have a tooltip with title and shortcut.

**Acceptance:** no command button shows text instead of an icon (except the labelled workspace buttons, which show both); each icon-only button has a tooltip.

### [X] Dialogs

**Description:** (P1) All dialogs share one frame: title, optional one-line description, content padded 16 px, and a button row at the bottom right with the primary action rightmost in Accent and Cancel as a secondary button. Enter runs the primary action (except in multi-line fields), Esc cancels. Dialogs open centred on the main window, are themed, and size to their content within the screen. Destructive confirmations name the action on the primary button (for example "Discard changes").

**Acceptance:** each existing dialog (text input, choice, entity edit, transform, toolpath filter, gcode editor, options) uses the frame; Enter and Esc behave as above.

### [X] Ergonomics rules

**Description:** (P1) Rules that apply to every UI change:
- Frequent actions are one click from the active workspace or the view; no frequent action is deeper than one drop-down.
- The view keeps at least 60 % of the window width at 1280 px with default panel widths.
- Every command shows its shortcut where it is offered (tooltip, menu, search).
- State is visible: active tool (checked button and HUD), snap states, units, stale toolpaths, background work.
- Errors are shown where they occur (field error text, notification), never only in a log.
- Destructive actions are undoable or confirmed.
- Keyboard: every panel is reachable by Tab/Shift+Tab, popups close with Esc, focus returns to the view after a command.

**Acceptance:** the acceptance flow of [acceptance-scenarios.md](acceptance-scenarios.md) scenario 1 can be done with the default window size without opening any menu other than workspace drop-downs.
