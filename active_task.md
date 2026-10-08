# Active Task

Status: in progress

## Request
MOP parameters redesign: presets replace styles (MOP only), two states (Own/Inherited), tool chosen from the library (diameter/profile/angle as info), V-Carve Flat Clearing Tool (separate flat tool in the same MOP), dedicated MOP Inspector. Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-parameters-presets.md`.

## Workflow stage
T0, T1 done (Preset/PresetLibrary/PresetResolver in Model/Presets.cs; PropState Inherit/Value; Workspace.SavePreset/UpdatePreset; .campresets; Part/Machining tool defaults removed; MOP ToolDiameter/ToolProfile/ToolVeeAngle still present until T2; test files use temp `Tool Diameter` values until T2). 637 tests pass. T2 done (tool from library only: ResolveTool/ToolError/ToolFilter, MopToolpaths errors, new MOP takes first matching tool; tests use TestTools helper; 640 pass). T3 done (FlatClearingTool schema prop replaces FlatBottomClearing; Toolpath.FollowUp/FollowUpTool; GcodeProducer adds a second MopJob; viewport draws it; 643 pass). Next: compaction, then T4.

## Subagents
None.

## Blockers
None.

## Next action
T4 per plan.md (inspector row model). Each task close: tests pass, update plan/active_task, commit on main, compaction. Specs implemented at T8. Env: `export PATH=$PATH:~/.dotnet`; never `pkill -f`. Previous plan (V-Carve modes) completed and committed.
