# CAM operations: 3D Profile

WHAT: 3D Profile MOP machines triangle-mesh surface sources with waterline and scanline methods, roughing and finishing, front and back faces, molds, and clip area. Shared MOP properties apply as in [operations-common.md](operations-common.md).
HOW: `Profile3DGenerator` samples a top-down `HeightField` built from transformed source triangles and returns a `Toolpath`; parameters resolve through `MopContext`. Manual 3D holding tabs are in [toolpath-features.md](toolpath-features.md).

## Scope

Surface sources only. Automatic 3D holding tabs excluded. Delivered methods and options are marked `[X]`; additive mode is `[P]`.

## Constraints

- Typical workflow: waterline rough with large flat end mill, then horizontal and/or vertical scanline finish with ball nose; vertical pass after horizontal pass gives finer finish. Bull nose finish is planned below.

## Requirements

### [X] Surface sources and height-field model

Source entities must be surface entities; transformed triangles are collected, missing or non-surface sources warn and are ignored, and no tool diameter or no surface warns with no toolpath. `HeightField` cells hold highest mesh Z at cell centre (NaN where no mesh); tool-tip height is maximum over tool footprint, minus ball-nose rise by distance from axis for ball nose. Accuracy is one cell.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `src/CutSense.Core/Cam/HeightField.cs` (`HeightField.Build`), `src/CutSense.Core/Cam/HeightField.cs` (`HeightField.ToolZ`), `tests/CutSense.Tests/Profile3DTests.cs` (`NonSurfaceSource_WarnsAndMakesNoPath`)

### [X] Waterline Rough

Per depth level from Stock Surface to Target Depth by Depth Increment, contours of flat-tool surface at level minus Roughing Clearance are pocket-filled between outer box and contours using Region Fill Style. Tool profile does not influence Waterline Rough; StepOver is fill offset spacing.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `src/CutSense.Core/Cam/HeightField.cs` (`HeightField.Contours`), `tests/CutSense.Tests/Profile3DTests.cs` (`WaterlineRough_DepthIncrement3_LayersEvery3`)

### [X] Waterline Finish

Per depth level, one tool-offset contour loop of tool surface at level minus Roughing Clearance is cut at level. Ball nose profile is respected; other profiles cut as flat end mill. StepOver is not used.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `src/CutSense.Core/Cam/HeightField.cs` (`HeightField.ToolSurface`), `tests/CutSense.Tests/Profile3DTests.cs` (`WaterlineFinish_IncrementZero_SingleLevel`)

### [X] Horizontal and Vertical scanlines

Horizontal scans lines parallel to X, Vertical parallel to Y. StepOver fraction times tool diameter is line spacing; Resolution (clamped 0.02 to 1) times tool diameter is sampling distance along line, at least cell size; Start Corner selects scan start corner and direction. Ball nose respected, other profiles flat. Roughing repeats lines at each Depth Increment cutting only where surface is below previous level; Finishing cuts only Target Depth level; Depth Increment 0 gives single Target Depth level. Base height is tool height plus Roughing Clearance, not below Target Depth.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `tests/CutSense.Tests/Profile3DTests.cs` (`Horizontal_StepOver01_Tool3_LinesAre03Apart`), `tests/CutSense.Tests/Profile3DTests.cs` (`Scanline_FollowsSurfaceHeight`)

### [X] Scanline Gradient Threshold

Threshold in degrees suppresses scanline run segments steeper than tan(threshold); 90 is unlimited.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `tests/CutSense.Tests/Profile3DTests.cs` (`GradientThreshold45_SuppressesSteepSegments`)

### [X] Boundary: Bounding Box and Margin

Bounding Box machines model bounding rectangle expanded by Boundary Margin on each side for scanlines, and outer waterline-rough box expanded by tool radius plus margin. Negative margin is clamped to 0.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema.All`)

### [X] Boundary: Shape Outline for scanlines

Scanline samples are skipped where no mesh lies under margin-radius footprint disc.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `src/CutSense.Core/Cam/HeightField.cs` (`HeightField.ToolZ`)

### [X] Clip Area

Clip Area Min/Max tool-centre rectangle: any non-zero coordinate enables clipping, all zero disables. Tool positions outside rectangle are excluded in scanlines and waterline contours; waterline-rough fill box is clip rectangle shrunk by tool radius plus margin.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `tests/CutSense.Tests/Profile3DTests.cs` (`ClipArea_LimitsToolPositions`)

### [X] Back Face generation

Back Face flips source triangles before height-field build: Flip Axis X gives (x, -y, Back Face Zero Z - z), Flip Axis Y gives (-x, y, Back Face Zero Z - z); toolpath is then generated in flipped orientation.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `tests/CutSense.Tests/Profile3DTests.cs` (`BackFace_FlipX_MirrorsYAndZ`)

### [X] Mold

Mold mirrors source Z (z' = -z) before generation, giving negative mold from positive shape.
Sources: `src/CutSense.Core/Cam/Profile3DGenerator.cs` (`Profile3DGenerator.Generate`), `tests/CutSense.Tests/Profile3DTests.cs` (`Mold_MirrorsZ`)

### [ ] Plane Slice Only

Description: simple plane slices for waterline routines; suits natural curved shapes, needed where perpendicular-sided engineered shapes fail. Works only with shapes without overhangs.
Acceptance: Plane Slice Only on perpendicular-sided shape without overhangs machines completely.

### [ ] Auto Arc Fitting

Description: Arc Fitting applies arc fitting to toolpath; Arc Fit Tolerance limits deviation, 0 chooses automatic value. Smoother and faster paths at possible small inaccuracy.
Acceptance: with Auto Arc Fitting on, toolpath moves are arcs within Arc Fit Tolerance of un-fitted path.

### [ ] Back Face Culling

Description: true ignores faces pointing away from front for speed; false disables culling, needed when triangle winding is inconsistent.
Acceptance: with Back Face Culling false, mesh with inconsistent winding still machines completely.

### [ ] Boundary: Selected Shapes

Description: Boundary Method Selected Shapes machines only listed 2D/3D Boundary Shape IDs.
Acceptance: with Boundary Shape IDs set to one shape, toolpath is restricted to that shape boundary.

### [ ] Boundary: Taper and negative margin

Description: Boundary Taper is angle in degrees from vertical for outer boundary edge giving cutter clearance at depth. Negative Boundary Margin (for example minus tool radius to keep scanlines inside shallow areas with reduced gradient threshold) contracts boundary.
Acceptance: with Taper set, boundary at Target Depth is offset by taper; with margin -tool radius, scanline area contracts by tool radius.

### [ ] Boundary: true Shape Outline for waterline

Description: waterline boundary follows outline of source models, not bounding-box outer region; margin greater than 0 recommended.
Acceptance: waterline toolpath on L-shaped model leaves region outside L outline uncut.

### [ ] Bull nose tool profile

Description: bull nose corner radius is respected in Waterline Finish and scanlines like ball nose, instead of flat end-mill drop-cutter.
Acceptance: with bull nose tool, Waterline Finish Z at step edge is raised by corner-radius profile relative to flat tool.

### [ ] Manual 3D holding tabs

Description: no automatic 3D tabs. Draw circle at origin with tab diameter, extrude spanning model plus tool margin with Arc Expand Tolerance, centre/rotate cylinders around model, add cylinders to MOP sources, set Boundary Method Selected Shapes and Boundary Shape IDs to main surface only.
Acceptance: generated toolpath leaves cylinders uncut and does not machine around cylinder ends.

### [ ] Back-face display and Part copy

Description: back toolpaths displayed in machined orientation, possibly overlaying front face; hiding surface layer or wireframe view makes them readable (see [ui/viewport.md](../ui/viewport.md)). Part holding front roughing/finishing can be copied to create back face Part (see [operations-common.md](operations-common.md)).
Acceptance: back toolpath overlay can be made readable by hiding surface layer, and copied Part generates back face with flipped axis settings.

### [ ] Related drawing-level settings

Description: especially useful for 3D in [gcode/output.md](../gcode/output.md): Rebuild Toolpath Before Post (Prompt avoids regenerating long toolpaths unnecessarily); Fast Plunge Height rapid down to distance above last cut depth, slightly larger than Depth Increment safest; Toolpath Visibility Selected Only.
Acceptance: with Rebuild Toolpath Before Post Prompt, creating gcode asks whether to regenerate; No uses last generated toolpaths.

### [ ] Positioning models

Description: load by File Open or drag file into window; if model not visible versus stock block, hide stock and Zoom To Fit. Model must face +Z toward viewer; Resize, Rotate, Align in CAD position it. Recommended for Z=0 at stock top: X Left 0, Y Bottom 0, Z Upper small negative (example -0.5); for Z=0 at work table: Z Centre 0.
Acceptance: Align with those values puts model lower-left at origin and top just below stock surface.

### [P] Additive mode

Reason: P3 experimental; extruder control needs post-processor support undefined in design scope.
Description: Additive true generates toolpath for extrusion heads from lowest to highest Z levels, lowest level starting at Stock Surface; best with Waterline Rough and small Depth Increment.
Acceptance: generated levels go low to high Z; no tool-compensation or spindle codes produced for this mode.
