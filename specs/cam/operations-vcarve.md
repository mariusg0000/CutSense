# CAM operation: V-Carve

WHAT: V-Carve MOP: carves closed 2D shapes (lettering, logos, outlines) with V cutter; depth follows local shape width; flat floors where width/depth limit exceeds cutter; inlay female/male.
HOW: Tip follows medial axis (skeleton). At distance R to nearest boundary, included angle A cuts width exactly when tip depth = R / tan(A/2) below Stock Surface; groove walls meet outline at surface. Common model: operations-common.md. Flat Clearing Tool/resolution: parameters-presets.md.

## Scope

Closed 2D shapes only. Excludes: open/3D/surface sources (ignored + warning), flat/ball cutter carving (Pocket/Engrave, operations-2d.md), mesh relief (operations-3d.md), tool choice/resolution (parameters-presets.md), cut-width rendering detail (../ui/viewport.md).

## Constraints

- Cutter tip modelled as point; no tip width/diameter property.
- Output moves straight (G1) only; curved skeleton edges approximated within Tolerance.

## Requirements

### [X] Operation and sources

V-Carve MOP type, insertable like other MOPs (operations-common.md). Sources: closed polylines, circles, rectangles, regions, text (converted with Text Curve Tolerance, ../config/config.md). Nesting even-odd: shape in shape = hole, shape in hole = island again. Overlapping separate shapes unioned before carving. Open shapes ignored + warning naming ignored entities. Text counters not carved (only stroke region).

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Cam/SourceShapes.cs` (`SourceShapes`)

### [X] Tool requirements

V-cutter only, chosen from library (parameters-presets.md): diameter (largest diameter; caps reachable width) and VeeAngle (included angle, degrees) read from library tool entry; no MOP-side diameter/profile/vee-angle override properties. Profile not V-cutter, or VeeAngle ≤0 or ≥180: error naming problem, no toolpath. Tool missing/unchosen: common tool error (operations-common.md).

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Model/Tools.cs` (`ToolFilter`)

### [X] Depth from width

Along skeleton: tip Z = Stock Surface − R / tan(A/2). Convex corners: skeleton reaches corner at depth 0 (sharp corners). Concave corners: groove rounded by cutter geometry. Depth limit messages issued when cutter reach caps depth (see Simple mode limit).

Rationale: Tip on skeleton → cutter side touches boundary exactly; outline stays exact, purpose of V-carve.

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`)

### [X] Simple and Advanced modes

VCarveMode: Simple (default) or Advanced.

Simple:
- Tip follows skeleton at R / tan(A/2); walls meet outline, edges straight.
- Max depth = min(Stock Surface − Target Depth when Target Depth below Stock Surface, else no target limit; cutter reach (Diameter/2) / tan(A/2)). Target Depth 0/not below surface = no limit beyond cutter reach. Inlay adjusts limit (Inlay req).
- Shape wider than limit → flat floor at limit depth: V cutter also runs outline inset by limit × tan(A/2) at floor depth when Flat Clearing Tool chosen (parameters-presets.md); no flat tool → warning floor not cleared.
- Where width within limit: no flat floor.

Advanced:
- Cutter runs outline ring at Target Depth d, outline inset by d × tan(A/2), top edge falls on outline at any stroke width.
- Stroke narrower than twice inset: Simple skeleton depth used for that part. Convex corners: tip rises along skeleton branch to outline corner at depth 0, corners sharp.
- Flat interior (region inset by d × tan(A/2)) not cut by V pass itself; cleared by Flat Clearing Tool follow-up (parameters-presets.md) or separate Pocket (FlatAreas req).

Depth Increment passes cap intermediate V passes in both modes (Depth passes req); final pass uncapped. Target Depth row shown in both modes.

Rationale: Dropping unconditional Target clamp in Simple (decision 2026-10-08-2600) keeps cone touching both edges, outline exact. Fixed depth independent of stroke width provided by Advanced outline ring. Optional thin-material limit reintroduced later (parameters-presets.md Simple Target Depth limit) with outline pass making limited depth geometrically correct. Separate flat tool/Pocket reuse gives better floor than V tip.

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`)

### [X] Depth passes

Depth Increment >0: pass k follows full path with Z limited to Stock Surface − k × Depth Increment; final pass full depth. 0 = one pass. Final Depth Increment not applicable. Applies V cutter only, not flat clearing levels.

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Cam/DepthLevels.cs` (`DepthLevels`)

### [X] Toolpath construction and ordering

- Skeleton/offset computed with Tolerance property (default 0.01 drawing units): curved boundaries flattened with it, curved skeleton edges approximated straight within it.
- Chain starts at skeleton end touching surface (convex corner): enters at depth 0, no plunge. Junctions joined without lifting (retrace at junctions). Closed loop without surface end (e.g. ring stroke): entered at shallowest point (plunge at Plunge Feedrate via LinkTo).
- Chains ordered by Optimisation Mode unless None; Start Point sets first chain position. Between chains: crossover rule (operations-common.md, operations-2d.md Common behaviours) with Max Crossover Distance; otherwise retract to Clearance Plane.
- FlatRegion: where skeleton R exceeds limit radius (limit × tan(A/2)), region = shape inset by limit radius. Basis for flat floor clearing and FlatAreas.

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Cam/NearestOrder.cs` (`NearestOrder`), `src/CutSense.Core/Cam/Toolpath.cs` (`PathWriter`)

### [X] Inlay

InlayMode: None (default), Female, Male. Inlay Margin/Inlay Gap rows shown only when mode ≠ None.

- Female: shape carved as pocket for insert; Target Depth = inlay depth; floor flat. Floor cleared by Flat Clearing Tool follow-up (parameters-presets.md); no flat tool → warning floor not cleared.
- Male: carves background around shape: region between outline grown by InlayMargin and shape (shape island). Depth limit = (surface − Target Depth) − InlayGap, so piece sits above female floor leaving glue gap. Groove around piece; separating piece from stock (e.g. Profile outside) and sanding back flush manual. Mirror geometry (../cad/editing.md) before male MOP to glue face-down into female. Margin/2 < limit × tan(A/2): groove cannot reach full depth → warning stating max reachable depth.
- Fit depends on real cutter angle/tip; tune InlayGap by test cut.

Rationale: Inlay unchanged by Simple/Advanced decision (2026-10-08-2600); gap leaves glue room, piece height offset by InlayGap.

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`)

### [X] Flat areas computation

FlatAreas(drawing, context, tools) returns flat regions: shape inset by limit × tan(A/2) where skeleton wider than limit (Simple), inset interior in Advanced. Empty list when no skeleton node wider than limit radius.

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`)

### [ ] Flat Areas to Geometry command

Description: UI command inserts FlatAreas regions into active layer for manual Pocket clearing with flat end mill. Core computation delivered (above); no UI caller delivered.
Acceptance: Command on V-Carve MOP adds inset region polylines to active layer; usable as Pocket source.

### [X] Cut-width display (delivered form)

Show Cut Widths (top view only): width shaded along path. Delivered width = constant tool diameter along V path; follow-up flat path shaded with flat tool diameter. Detail: ../ui/viewport.md.

Rationale: V-carve depth varies along path, so constant diameter shading cannot show true cut width or uncut flat areas; see [ ] below.

Sources: `src/CutSense.App/ViewportControl.cs` (`ViewportControl`), `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`)

### [ ] Cut-width display as union of discs

Description: Shade union of discs radius R (distance to boundary at each skeleton point) along path, so uncut flat areas/insufficient depth visible. Delivered: constant tool diameter (above).
Acceptance: Point inside flat area wider than limit shows unshaded with no flat tool chosen.

### [X] Applicable properties

Common per operations-2d.md matrix V column (incl. Stepover Feedrate for flat clearing only). V-specific (schema): Tolerance, VCarveMode, FlatClearingTool, FlatClearingStepOver, FlatClearingDepthIncrement, InlayMode, InlayMargin, InlayGap. Flat Clearing StepOver/DepthIncrement shown only with flat tool chosen; Inlay Margin/Gap only with inlay ≠ None. Not applicable: lead moves, holding tabs, side profile, Roughing Clearance, Milling Direction, Collision Detection, StepOver, Cut Width, Inside/Outside, Corner Overcut, Final Depth Increment (flat-clearing semantics in parameters-presets.md).

Messages report: effective cutter depth limit, flat floor without clearing tool, ignored open shapes, warnings from Inlay/Prepare, toolpath length/statistics via generation logging (operations-common.md).

Sources: `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`), `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`)
