# CAM parameters: presets, tool selection, MOP Inspector

WHAT: How MOP parameters held/inherited/edited: presets instead of styles, two value states, tool from library, V-Carve flat clearing tool, MOP Inspector.
HOW: Property Own or Inherited; Inherited resolves preset → auto → schema default. Tool = library reference (ToolNumber), never typed diameter/profile/angle. Inspector = dedicated form from Core property rows; generic grid for other objects. Tool library contents/storage/cache conflict: styles-libraries.md. Common properties: operations-common.md.

## Scope

MOP parameters all types, preset/tool-library interaction, Inspector. Excludes: tool properties/library files (styles-libraries.md), entity/Part/Machining/settings grids (../ui/workspace.md), gcode emission of follow-up job (../gcode/output.md; emission fact brief here).

## Constraints

- Development status: existing files/libraries converted in place; no migration code (decision 2026-10-08-2700).

## Requirements

### [X] Presets replace styles

Preset: named set of MOP values, chosen only on MOP (`Mop.Preset`). Preset libraries: `.campresets` files in system folder (storage/backup detail: styles-libraries.md). Inspector actions: Save as preset (MOP own values → new preset; MOP slots become Inherited, cached values kept), Update preset (MOP own values written into current preset; MOP slots become Inherited). Update with no current/missing preset: error, no write. Missing preset at resolution: treated as no preset values; cached values in file kept.

Removed entirely (superseded): Part/Machining style levels, style parents/chain, default style, style-library material search, MOP Style property.

Rationale: Four-level style chain made value origin unclear; one preset per MOP gives single visible origin, covers `same settings for many MOPs` (decision 2026-10-08-2700).

Sources: `src/CutSense.Core/Model/Presets.cs` (`PresetResolver`), `src/CutSense.Core/Model/Presets.cs` (`PresetLibrary`), `src/CutSense.Core/Session/Workspace.cs` (`Workspace`)

### [X] Two value states and resolution order

Property state Own (explicit value) or Inherited only (`PropState.Value`/`Inherit`). Inherited resolution: 1 preset value (MOP preset, first library containing name wins), 2 auto computed value, 3 schema default. Auto defined: Stock Surface = Part stock surface else Machining stock surface (Lathe: half stock size Y); Target Depth = Stock Surface − stock SizeZ; both only when stock defined, else no auto value. Auto Target = through stock.

Inherited field empty, placeholder shows resolved-to-be value; typing sets Own; own marker (dot) next to label; clicking marker or clearing text → Inherited. No state menu.

Resolved-value cache unchanged: inherited resolved values stored in file unless Own; file opens same without system libraries (cache mechanics/conflict: styles-libraries.md).

Rationale: Default/Auto/Value menu + reset exposed internal model on every field; merged Inherited + placeholder/dot shows value in use without menu (decision 2026-10-08-2700).

Sources: `src/CutSense.Core/Model/PropertySet.cs` (`PropState`), `src/CutSense.Core/Model/MopContext.cs` (`MopContext`), `src/CutSense.Core/Model/Presets.cs` (`PresetResolver`), `src/CutSense.Core/Model/PropertyCache.cs` (`PropertyCache`)

### [X] Tool from library

Tool row: dropdown of Machining tool library tools (`styles-libraries.md` for library choice/default), filtered by operation (`ToolFilter`): V-Carve V-cutters only; Lathe lathe tools only; others all except lathe tools. Flat Clearing Tool dropdown: None + tools excluding V-cutter/Lathe/Drill profiles.

New MOP tool: preset ToolNumber when preset supplies it, else first matching tool in library. ToolNumber 0 (no choice): error `choose tool` naming MOP, no toolpath. Number absent from library: error `tool T<n> is not in library`, no toolpath (no guessed diameter/profile).

Removed: MOP Tool Diameter/Tool Profile/Tool Vee Angle properties; Part/Machining tool number/diameter/profile defaults. Diameter/profile/vee angle always from library entry.

Rationale: Typed number/diameter cannot be known from multi-tool library and can disagree with entry; library reference removes inconsistency, missing tool is error not guess (decision 2026-10-08-2700).

Sources: `src/CutSense.Core/Model/Tools.cs` (`ToolFilter`), `src/CutSense.Core/Model/MopContext.cs` (`MopContext`), `src/CutSense.Core/Session/PropertyRows.cs` (`PropertyRows`)

### [X] Tool info line (delivered form)

Read-only Tool Info row under Tool: `Ø<diameter> · <profile>` for normal tools, `Ø<diameter> · V <angle>°` for V-cutter. Empty when no tool resolves.

Sources: `src/CutSense.Core/Session/PropertyRows.cs` (`PropertyRows`)

### [ ] Flutes in tool info line

Description: Info line also shows flute count. Delivered: diameter/profile or V angle only, no flutes.
Acceptance: Selecting 2-flute Ø6 end mill shows flutes value in info line.

### [X] V-Carve flat clearing tool

FlatClearingTool: None (default) or library tool (filter above). Replaces Flat Bottom Clearing (None/Same Tool) entirely — Same Tool clearing with V tip removed.

With tool chosen, V pass emits follow-up toolpath (`Toolpath.FollowUp`, `FollowUpTool` = flat tool index); gcode emits follow-up as second job with tool change to flat tool (../gcode/output.md). Floors cleared: Simple = flat areas at depth limit (operations-vcarve.md), Advanced = inset interior, Female inlay = floor. FlatClearingStepOver (fraction of flat tool diameter, default 0.4) spacing; row shown only with tool chosen. None + Female inlay: warning floor not cleared. None + Simple flat floor: warning (operations-vcarve.md).

Rationale: V-tip floor clearing inefficient/poor surface; separate flat tool is real workflow, kept in same MOP so job stays together; Flat Areas to Geometry remains manual separate-Pocket alternative (decision 2026-10-08-2700, operations-vcarve.md).

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Cam/Toolpath.cs` (`Toolpath`), `src/CutSense.Core/Post/GcodeProducer.cs` (`GcodeProducer`), `src/CutSense.Core/Session/PropertyRows.cs` (`PropertyRows`)

### [X] V-Carve flat clearing in depth levels

FlatClearingDepthIncrement: own row shown with flat tool chosen; stepdown of flat tool only (MOP Depth Increment = V cutter only, operations-vcarve.md). 0 = one pass at floor.

Levels c = k × increment, then floor (limit = floor depth, t = tan(A/2)): material left by V pass = region inset by (2×limit − c) × t. Empty remainder → level skipped (islands start at own height). Tool centres per level: inside region inset by c × t + flat tool radius AND inside left material widened by tool radius (walls not gouged, air above cone not re-cut beyond widened remainder). Fill: outside offsets, step = FlatClearingStepOver × flat diameter. Simple + flat tool: V cutter also outline pass at floor depth (operations-vcarve.md). Follow-up cut-width display uses flat tool diameter (operations-vcarve.md).

Limit: V cones along skeleton inside flat area not subtracted; some air re-cut.

Rationale: Thin flat tool breaks removing full depth at once; V cone already removed material near walls, so per-level remainder derived geometrically from cone (no heightmap) avoids surface-everywhere air passes (design rationale).

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Cam/RegionFill.cs` (`RegionFill`)

### [X] V-Carve Simple: Target Depth as optional limit

Simple mode: max depth = min(Stock Surface − Target Depth [only when Target Depth below Stock Surface], cutter reach Diameter/2 / tan(A/2)). Target Depth default 0 / not below surface = no target limit. Wider shape → flat floor at limit, outline pass + flat clearing levels as above; no flat tool + flat floor → warning. Advanced unchanged except cutter-reach cap applies in Prepare for all modes. Inlay: limit reduced by InlayGap (operations-vcarve.md).

Rationale: Thin material: unlimited Simple cuts as deep as cutter reaches, through stock; limited depth made geometrically correct by outline pass + level clearing (approved refinement after decision 2026-10-08-2600).

Sources: `src/CutSense.Core/Cam/VCarveGenerator.cs` (`VCarveGenerator`), `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema`)

### [X] MOP Inspector

Dedicated Inspector for single MOP (App `MopInspector`, built from Core `PropertyRows`): header Name + Enabled; Preset dropdown + Save/Update preset buttons; sections in order Header, Tool, Depth, operation-specific, Feeds and speeds; collapsed More for rest (PrimitiveIds/GroupIds/Start Point/Tag). Fields shown only when relevant: Target Depth both V modes; Inlay Margin/Gap only inlay ≠ None; Flat Clearing StepOver/DepthIncrement only with flat tool. Choices ≤3 options = segmented buttons, more = dropdown. Inputs narrow, right-aligned, unit shown. Help = tooltip (`MopHelp`). No state menu, no help box. Multi-selection: common rows shared across selected MOPs (blank where differ, edit applies to all; `PropertyRows.Common`).

Labels plain (e.g. Inlay: None/Female/Male raw enum names in rows).

Rationale: Dedicated form replaces generic grid for MOPs; section order = working order, relevance filtering keeps V-Carve/inlay fields out until needed (decision 2026-10-08-2700).

Sources: `src/CutSense.App/MopInspector.cs` (`MopInspector`), `src/CutSense.Core/Session/PropertyRows.cs` (`PropertyRows`), `src/CutSense.Core/Session/PropertyRow.cs` (`RowKind`), `src/CutSense.Core/Session/MopHelp.cs` (`MopHelp`)
