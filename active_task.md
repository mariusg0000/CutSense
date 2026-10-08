# Active Task

Status: in progress

## Request
MOP parameters redesign: presets replace styles (MOP only), two states (Own/Inherited), tool chosen from the library (diameter/profile/angle as info), V-Carve Flat Clearing Tool (separate flat tool in the same MOP), dedicated MOP Inspector. Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-parameters-presets.md`.

## Workflow stage
T0, T1 done (Preset/PresetLibrary/PresetResolver in Model/Presets.cs; PropState Inherit/Value; Workspace.SavePreset/UpdatePreset; .campresets; Part/Machining tool defaults removed; MOP ToolDiameter/ToolProfile/ToolVeeAngle still present until T2; test files use temp `Tool Diameter` values until T2). 637 tests pass. T2 done (tool from library only: ResolveTool/ToolError/ToolFilter, MopToolpaths errors, new MOP takes first matching tool; tests use TestTools helper; 640 pass). T3 done (FlatClearingTool schema prop replaces FlatBottomClearing; Toolpath.FollowUp/FollowUpTool; GcodeProducer adds a second MopJob; viewport draws it; 643 pass). T4 done (PropertyRow: Segmented/Info kinds, Unit/Section/Visible/Placeholder/IsOwn/Reset, state members removed; MOP rows ordered by section Header/Tool/Depth/ops/Feeds and speeds/More, Tool and Flat Clearing Tool dropdown rows by library tool name (also accept the tool number), Tool Info row, visibility rules, empty text resets; PropertyGrid state button/hint removed, reset button kept; MopContext.ResolveInherited; 647 pass). T5 done (App/MopInspector.cs: sections, narrow inputs with placeholder/unit, own dot resets, segmented rows, collapsed More, Save/Update preset buttons; MainWindow routes single-MOP selection to it; PropertyGrid state UI already removed in T4; System tab already "Presets"; App builds, visual check at T7). T6 done (backup ~/CamAll-backup-2026-10-08/; only ~/Untitled.camall existed and was converted to preset/ToolNumber 6, post OK; styles had only the unnamed default style, dropped; ~/.config/CamAll/styles removed; no repo fixtures). T7 done (full suite 647 pass, build 0 errors; app checked: inspector Simple/Advanced, tool dropdown + info line, Flat Clearing Tool end mill adds follow-up path, Sim gcode shows T1 D=3 and T6 D=12; preset save/update covered by core tests only, not driven in GUI; minor: inspector clipped at right edge in Sim tab). Next: compaction, then T8.

## Subagents
None.

## Blockers
None.

## Next action
T8 per plan.md (specs: implemented docs, Design [X], specs.md, project-context). Each task close: tests pass, update plan/active_task, commit on main, compaction. Specs implemented at T8. Env: `export PATH=$PATH:~/.dotnet`; never `pkill -f`. Previous plan (V-Carve modes) completed and committed.
