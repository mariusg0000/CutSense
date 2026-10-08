# Configuration and system folder

WHAT: Defines the global configuration options (Tools - Options and the System tab Configuration folder), their meaning and proposed defaults, persistence, and the system folder with its path macros.
HOW: Configuration is per user, outside any drawing; a drawing only overrides what the Drawing Template carries ([document-model.md](document-model.md)). Settings are saved to one text file in the system folder by Tools - Save settings or at exit ([utilities-tools.md](utilities-tools.md)). Options marked "restart" take effect at the next start.

## Scope

All options grouped by theme, each with phase, meaning, and a proposed default. Options of other documents' features are listed here and referenced there. Per-drawing view toggles are in [ui-viewport.md](ui-viewport.md); per-MOP defaults are in [cam-styles-libraries.md](cam-styles-libraries.md). Defaults marked "proposed" are CamAll choices; the reference product's documentation gives none for them.

Approval (document scope): specification approved 2026-10-07; implementation not approved.

Implemented (P1 part, remaining parts not built): [ui-config-app.md](../implemented/ui-config-app.md)

## Requirements

### [ ] Options dialog and persistence

**Description:** (P1) Tools - Options opens a grid of options grouped by category with a description line for the selected option; the same grid is in the System tab, Configuration folder ([ui-workspace.md](ui-workspace.md)). Edits apply immediately unless marked "restart". Saved by Tools - Save settings, and at exit if **Save settings on exit** is checked (default on). The configuration file is overwritten with numbered backups ([document-model.md](document-model.md)). A missing or unreadable configuration file yields defaults and a message; unknown options in the file are preserved.

**Acceptance:** change an option, Save settings, restart: the value persists; with a corrupt file the application starts with defaults and reports it.

### [ ] System folder and path macros

**Description:** (P1) The **System Path** option is the root folder holding libraries (styles, tools), post processors, drawing templates, samples, scripts, plugins, and the reserved Materials and Machine Definitions folders. It accepts macros: `{$common}` (the machine-wide application data folder) and `{$user}` (the current user's application data folder), plus `{$home}` (proposed). Proposed default `{$user}/CamAll`. On first start the folder is created and filled with the shipped content (default libraries `Standard-mm`, `Standard-in`, `Default-mm`, `Default-in`, post processors, the nameplate template, samples). Tools - Browse system folder opens it in the system file manager. A copy of the folder from another installation is the supported way to move settings.

**Acceptance:** with `{$user}` expanding to a test path, a first start creates all subfolders; changing System Path then restarting uses the new folder.

### [ ] Display options

**Description:** (P1 unless stated)
- **Display Mode** (restart): rendering back-end choice ([platform-architecture.md](platform-architecture.md)); a safe software mode is always available and is forced when Shift is held while starting. Proposed values: Accelerated, Compatible (legacy), Software.
- **GLSL Shader Version** (P2, restart): 110 (older, widest compatibility) or 330 (newer drivers); applies to the accelerated mode.
- **View Projection Mode:** Orthographic (dimensions independent of depth) or Perspective. **View Focal Length Scale:** for Perspective, the eye distance is the viewport height times this scale; smaller gives stronger perspective but may clip large objects.
- **Theme:** Dark, Warm or Cool (default Dark), see [ui-theme.md](ui-theme.md).
- **View Background Color**, **View Text Color**, **Grid Color**, **Select Color** (colour of selected shapes), **Select Fade** (percent by which unselected shapes are faded while a selection exists), **Cut Width Color**, **Default Stock Color**, **Toolpath Line Color**, **Toolpath Arc Color**, **Toolpath Rapid Color**. Each colour is empty by default, meaning the colour of the matching view token of the active theme ([ui-theme.md](ui-theme.md)); a set value overrides the theme.
- **Arc Display Degrees:** angle between display segments of arcs; smaller is smoother and slower. **Spline Curve Steps:** segments used to display a spline (display only; geometry operations use the tolerance below).
- **Backface Culling:** do not draw mesh faces whose normal faces away (right hand rule); faster and clearer. **View 3D Wireframe:** draw meshes as wireframe. **Use Surface Selection Color:** selected meshes use the selection colour.
- **Show Grid** (default on), **Grid Info (Metric)** and **Grid Info (Inches)**: used for the grid of the matching drawing units, each with Drawing Units, Minimum (X, Y of the lower-left visible grid point), Maximum (X, Y of the upper-right), Major Scale (units per major step), Minor Scale (units per minor step). See [ui-viewport.md](ui-viewport.md).
- **Thinking Message:** text shown in the message area while calculating (a playful default is allowed).
- **Menu Font Family**, **Menu Font Size** (P3): only on platforms where the toolkit cannot follow the system font.
- **Default Layer Pen Width:** pen width of new layers (used for printing, [ui-viewport.md](ui-viewport.md)).

**Acceptance:** changing Toolpath Rapid Color changes rapids on the next redraw; View Projection Mode Perspective with Focal Length Scale 1 and 0.5 gives a visibly stronger effect for 0.5; a Display Mode change shows a restart notice.

### [ ] Interaction options

**Description:** (P1 unless stated)
- **Snap to Grid** (also View menu, Ctrl+G): points snap to minor grid units. **Snap to Points:** snap to control points, centres, and other significant points.
- **Repeat Commands:** drawing commands repeat until Esc or middle click.
- **Rotation Mode:** how the view is rotated: **Alt+Left** (Alt held, drag with left button), **Left+Middle** (press middle then drag left; middle may be released), **Left+Right** (press right then left and drag; right may be released). Default proposed Alt+Left.
- **Selected Entity Focus:** when selecting a drawing object, expand and scroll the tree to it; Ctrl+Tab toggles tree focus ([ui-workspace.md](ui-workspace.md)); Alt+Tab is not used because the operating system owns it.
- **Holding Tab Drag Toolpath Refresh:** if true, tabs are re-applied to toolpaths while being dragged; otherwise at the next toolpath generation ([cam-toolpath-features.md](cam-toolpath-features.md)).
- **Auto-Apply Transformations:** if true, rotate, move, resize, and array copies are baked into the entity and the transform matrix is reset; cases that cannot be baked (for example rotating a circle about the X or Y axis) keep the matrix ([cad-editing.md](cad-editing.md)).
- **Language** (P3, restart): UI language; translation files are separate and downloaded on request ([ui-workspace.md](ui-workspace.md)).

**Acceptance:** with Auto-Apply on, moving a polyline leaves an identity matrix; with Rotation Mode Left+Middle, Alt+drag does not rotate.

### [ ] Geometry and precision options

**Description:** (P1)
- **Spline to Polyline Tolerance:** maximum error (drawing units) when splines are converted for operations such as toolpaths; smaller is more accurate and slower.
- **Text Curve Tolerance:** maximum error of text outlines converted to polylines, in font units (0 to 2048).
- **Arc Fit Tolerance:** tolerance when arcs are fitted to line segments; 0 means an automatically computed value. **Auto Arc Fitting:** apply arc fitting in operations such as plane slicing.
- **Offset Backtrack Check:** detect and remove back-tracking glitches in polylines inside the offset routine; such glitches otherwise give unexpected offsets.
- **Waterline Safety Check** (P2): refuse to create gcode when 3D waterline toolpaths are suspected to contain errors.
- **STEP Resolution** (P2): chord deviation, in drawing units, used when STEP surfaces are converted to triangles; default 0.05 ([io-formats.md](io-formats.md)).
- **Worker Threads:** number of simultaneous calculation threads; default proposed as the number of CPU cores; 1 disables parallelism. Results must not depend on the value ([product-overview.md](product-overview.md)).

**Acceptance:** Worker Threads 1 and 8 produce identical gcode; Spline to Polyline Tolerance reduced by ten gives a finer polyline.

### [ ] File and document options

**Description:** (P1 unless stated)
- **Drawing Template:** path of a native file used for new drawings and for non-native files opened ([document-model.md](document-model.md)). **Drawing Units:** units of new drawings; overridden by the template.
- **File Backups:** number of `.b1`, `.b2`, ... backups kept when saving native, library, and post processor files; proposed default 2.
- **Default GCode Extension:** extension suggested for gcode files; proposed `.nc`. **GCode Editor:** external editor command for Machining - Edit gcode; when empty, the system's default text editor (an internal viewer is P3) ([gcode-output.md](gcode-output.md)).
- **Out File Prompt:** when the gcode destination is asked for: **If Exists** (prompt when the output file exists), **Always** (always ask), **Never** (overwrite without asking). Proposed default If Exists. A missing output folder is offered for creation. The default folder of the dialog is chosen in this order: the Part's Out File folder (for a Part or single MOP), the Machining Out File folder, the drawing file's folder, the last browsed folder; a folder that does not exist is skipped.
- **Default Font Family:** font for text entities without a font. **Default Layer Color:** colour of new layers. **Default Script Entity** (P3): script inserted by Draw - Script object ([cad-scripting.md](cad-scripting.md)).
- **Diagnostic Level:** 0 to 4 message verbosity ([ui-workspace.md](ui-workspace.md)).
- **Check Version At Start:** check the web for a newer version at launch; downloads one small text file with the latest version number, nothing else is sent.
- **File Open Worker Thread** (platform-dependent): read files on a background thread to keep the UI responsive; implementation-defined.
- **DXF Options - Export 3D Polylines** (P2, default off), **Gerber - Flatten**, **Gerber - Subtract Layers**, **Gerber - Union Layers**, **Gerber - Union Traces** (P2): see [io-formats.md](io-formats.md).
- **Print options** (P2): Print Color, Border Size, Margins, Page Orientation, Printer Units, Line Width Scale are persisted as options ([ui-viewport.md](ui-viewport.md)).

**Acceptance:** File Backups 3 keeps `.b1` to `.b3`; Out File Prompt Never overwrites an existing output without a dialog; with GCode Editor empty, Edit gcode opens the system editor.

### [ ] Proposed CamAll additions

**Description:** (P1) Two settings are added where the reference product has none: **Auto Regenerate Toolpaths** (On/Off, default On): when Off, property changes mark toolpaths out of date and the user regenerates with Ctrl+T, which helps slow 3D operations ([cam-operations-common.md](cam-operations-common.md)); and **Undo Depth** (default 100) ([document-model.md](document-model.md)).

**Acceptance:** with Auto Regenerate Off, editing a depth increment leaves the old toolpaths shown with an out-of-date marker until Ctrl+T.

**Rationale:** interactive editing of 3D operations is slow in the reference product; an explicit opt-out is the simplest remedy.

## Open Questions

- Defaults flagged "proposed" are not taken from the reference product and may be revised during implementation.
- Whether options are stored in one file or per category is left to [platform-architecture.md](platform-architecture.md).
