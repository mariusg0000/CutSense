# Utilities and Tools menu

WHAT: Defines the Tools menu commands and the speeds and feeds calculator.
HOW: Utilities are independent of toolpath generation: they read the selection, the configuration ([config-system.md](config-system.md)), or the libraries, and report through dialogs or the message window ([ui-workspace.md](ui-workspace.md)). The calculator never writes back into a MOP.

## Scope

Menu layout, shortcuts, and every Tools menu command. The Options dialog content is in [config-system.md](config-system.md). Measure and extremas are specified here; entity editing commands are in [cad-editing.md](cad-editing.md).

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P2 scope marked [X] or [~]): [utilities-speeds-feeds.md](../implemented/utilities-speeds-feeds.md) (speeds and feeds calculator only).

## Requirements

### [ ] Tools menu

**Description:** (P1 unless stated) Commands in menu order:
- **Save settings:** saves the configuration and every modified library (styles, tools) and post processor.
- **Save settings on exit:** check item; when on, the above is done automatically at exit.
- **Browse system folder:** opens the system folder ([config-system.md](config-system.md)) in the system file manager.
- **Options:** opens the options window.
- **Check for new version:** one-off check, same data rule as the start-up check.
- **Clear messages:** empties the message window.
- **Get object extremas:** see below.
- **Measure** (key M): see below.
- **Reload post processors:** re-reads all post processor definitions from disk, for changes made by another instance or an external editor ([gcode-postprocessor.md](gcode-postprocessor.md)).
- **Simulate with external simulator** (P3): see below.
- **Download latest translations** (P3): fetches current translation files ([ui-workspace.md](ui-workspace.md)).
- **Set file associations** (P1, Windows only): registers `.cts` with the running installation.

**Acceptance:** each command is present and enabled when applicable; Save settings on exit state persists.

### [ ] Get object extremas

**Description:** (P1) For the selected entities a dialog shows **Min** and **Max** (X, Y, Z of the bounding box), and **Width**, **Height**, **Depth** in drawing units. Transformations are applied; for curves the true extent (not the control polygon) is used. With nothing selected the whole visible drawing is used. The values can be copied. The same computation is available to scripts ([cad-scripting.md](cad-scripting.md)).

**Acceptance:** a circle of radius 10 centred at (0, 0, 0) reports Min X=-10, Y=-10, Max X=10, Y=10, Width 20, Height 20, Depth 0.

### [ ] Measure

**Description:** (P1) Measure (key M) lets the user pick two points (with snapping, [ui-viewport.md](ui-viewport.md)); a temporary line is drawn and a result window shows the distance, delta X, delta Y, delta Z, and the angle in the work plane. The line is not added to the drawing; the command repeats until Esc.

**Acceptance:** picking (0, 0) and (3, 4) reports distance 5, delta X 3, delta Y 4.

### [ ] Simulator hook

**Description:** (P3) A command starts an external 3D machining simulator on the gcode just produced. A simulator definition is a command line template with `{$gcode}` (path of the output file) set in the post processor's post-build command ([gcode-postprocessor.md](gcode-postprocessor.md)). Simulators that need stock and tool data are fed through post processor macros for stock and tool; the Stock object must be defined in the Machining or Part options ([cam-operations-common.md](cam-operations-common.md)). CutSense ships post processors for at least one simulator-aware controller flavour. The built-in simulation is not required (see [product-overview.md](product-overview.md)).

**Acceptance:** with a configured command, the menu item launches it with the file path substituted; with no stock defined, the command refuses with a message naming the missing stock.

**Rationale:** a real material-removal simulator is a separate product; handing a stock and tool description to an existing tool covers the need cheaply.

### [X] Speeds and feeds calculator

**Description:** (P2) Opened from a MOP's context menu. A dialog with six fields: **Num flutes** (number of teeth), **Diameter**, **Tooth Loading** (feed per tooth), **Surface Speed**, **Feedrate**, **RPM**. Initial values come from the MOP (Tool Diameter, Cut Feedrate, spindle speed) and the tool library (Num flutes, Tooth Load). Five calculate buttons each compute one value from the others, with the formula and variables shown beside it:

| Button | Computes | Formula (metric: Diameter in mm, Surface Speed in m/min) |
|---|---|---|
| 1 | Tooth Loading | Feedrate / (RPM × Flutes) |
| 2 | Surface Speed | RPM × π × Diameter / 1000 |
| 3 | Feedrate | RPM × Tooth Loading × Flutes |
| 4 | RPM (from feed) | Feedrate / (Tooth Loading × Flutes) |
| 5 | RPM (from speed) | Surface Speed × 1000 / (π × Diameter) |

Typical use: enter flutes, diameter, tooth loading, and surface speed from the cutter maker's data; press 5 then 3 to get RPM and feed. If the machine cannot reach those, type the limit into RPM or Feedrate and press the buttons for the remaining values (1, 2, or 4) to see the effect on tooth load and surface speed. Imperial: Diameter and Feedrate in inches and inches per minute, Surface Speed in feet per minute; formulas adjusted for unit conversion. Results are copied manually into the MOP; nothing is written back. A short warning in the dialog states that values are rough guidelines.

**Acceptance:** 6 mm, 3 flutes, tooth load 0.01, surface speed 150: button 5 gives 7958 rpm, then button 3 gives 238.74 mm/min. With RPM overridden to 10000: button 3 gives 300 mm/min and button 2 gives 188.5 m/min. With 4 flutes and tooth load 0.1: button 3 gives 3183.2 mm/min; entering Feedrate 2000, button 4 gives RPM 5000, button 2 gives 94.25 m/min; with RPM kept at 7958, button 1 gives 0.0628 mm/tooth.

**Rationale:** the reference page labels feed as "m/min" in one place; its own numbers show it is mm/min, and CutSense uses mm/min.

## Open Questions

- Imperial surface speed unit: the reference text says "inch/min"; the usual machinist unit is feet per minute and CutSense uses that. To be confirmed during implementation.
- Whether the spindle speed shown in the dialog is a MOP property depends on [cam-operations-common.md](cam-operations-common.md); if none exists, RPM starts empty.
