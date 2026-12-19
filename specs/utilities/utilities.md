# Utilities and Tools menu

WHAT: Defines the Tools menu commands and the speeds and feeds calculator.
HOW: Utilities are independent of toolpath generation: they read the selection, the configuration ([configuration](../config/config.md)), or the libraries, and report through dialogs or the message window. The calculator never writes back into a MOP.

## Scope

Menu layout, shortcuts, and every Tools menu command. Options dialog content lives in [configuration](../config/config.md). Measure and extremas are specified here; entity editing commands live in the CAD specifications. The built-in material-removal simulator is specified with the CAM simulator, not here; only the external simulator hook is specified here.

## Requirements

### [ ] Tools menu

Description: (P1 unless stated) Commands in menu order:
- Save settings: saves the configuration and every modified library (styles/presets, tools) and post processor.
- Save settings on exit: check item; when on, the above is done automatically at exit.
- Browse system folder: opens the system folder in the system file manager.
- Options: opens the options window.
- Check for new version: one-off check, same data rule as the start-up check.
- Clear messages: empties the message window.
- Get object extremas: see below.
- Measure (key M): see below.
- Reload post processors: re-reads all post processor definitions from disk, for changes made by another instance or an external editor.
- Simulate with external simulator (P3): see below.
- Download latest translations (P3): fetches current translation files.
- Set file associations (P1, Windows only): registers the document extension with the running installation.
Acceptance: each command is present and enabled when applicable; Save settings on exit state persists. Marks follow the source specification for every command except the speeds and feeds calculator below.

### [ ] Get object extremas

Description: (P1) For the selected entities a dialog shows Min and Max (X, Y, Z of the bounding box), and Width, Height, Depth in drawing units. Transformations are applied; for curves the true extent (not the control polygon) is used. With nothing selected the whole visible drawing is used. Values can be copied. The same computation is available to scripts.
Acceptance: a circle of radius 10 centred at (0, 0, 0) reports Min X=-10, Y=-10, Max X=10, Y=10, Width 20, Height 20, Depth 0.

### [ ] Measure

Description: (P1) Measure (key M) lets the user pick two points (with snapping); a temporary line is drawn and a result window shows the distance, delta X, delta Y, delta Z, and the angle in the work plane. The line is not added to the drawing; the command repeats until Esc.
Acceptance: picking (0, 0) and (3, 4) reports distance 5, delta X 3, delta Y 4.

### [ ] Simulator hook

Description: (P3) A command starts an external 3D machining simulator on the gcode just produced. A simulator definition is a command line template with the gcode path placeholder set in the post processor's post-build command. Simulators that need stock and tool data are fed through post processor macros for stock and tool; the Stock object must be defined in the Machining or Part options. The built-in simulation is not required here.
Acceptance: with a configured command, the menu item launches it with the file path substituted; with no stock defined, the command refuses with a message naming the missing stock.
Rationale: a real material-removal simulator is a separate product; handing a stock and tool description to an existing tool covers the need cheaply.

### [X] Speeds and feeds calculator

Dialog opened from a MOP context menu, with six fields: Num flutes, Diameter, Tooth Loading (feed per tooth), Surface Speed, Feedrate, RPM. Initial values come from the MOP (tool diameter, cut feedrate, spindle speed) and the tool library (num flutes, tooth load). Five calculate buttons, each computing one value from the others, formula and variables shown beside the button: (1) Tooth Loading = Feedrate / (RPM x Flutes); (2) Surface Speed = RPM x pi x Diameter / 1000 metric (m/min) or /12 imperial (ft/min, diameter and feedrate in inches and in/min); (3) Feedrate = RPM x Tooth Loading x Flutes; (4) RPM from feed = Feedrate / (Tooth Loading x Flutes); (5) RPM from speed = Surface Speed x 1000 / (pi x Diameter) metric, adjusted by the imperial conversion. Formulas live in Core; formulas dividing by a zero value return nothing (blank result). Results are copied manually into the MOP; nothing is written back. A short warning in the dialog states values are rough guidelines. Example: 6 mm, 3 flutes, tooth load 0.01, surface speed 150 gives RPM 7958 by button 5, then feedrate 238.74 mm/min by button 3.
Rationale: the reference page labels feed as m/min in one place; its own numbers show mm/min, and metric feedrate here is mm/min. Imperial surface speed is ft/min.
Sources: `src/CutSense.Core/Cam/SpeedsFeeds.cs` (`SpeedsFeeds`), `src/CutSense.Core/Cam/SpeedsFeeds.cs` (`Initial`), `src/CutSense.App/SpeedsFeedsDialog.cs` (`SpeedsFeedsDialog`), `src/CutSense.App/MainWindow.Tree.cs` (`SpeedsFeeds`), `tests/CutSense.Tests/SpeedsFeedsTests.cs` (`SpeedsFeedsTests`)
