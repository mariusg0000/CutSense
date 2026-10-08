# Active Task

Status: in progress

## Request
Material removal simulator (heightmap, OpenGL, from gcode, animated, free + axis rotation). Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-simulator.md`.

## Workflow stage
T1 done (Move.Line/Tool; Parse(..., expandCycles) expands G81/82/83; default Parse unchanged). T2 done (Cam/Simulation/StockHeightmap.cs, MaterialSimulator.cs: SimTool, AdvanceTo, TakeDirty, RapidHits, MissingTools, ResolveTool; BullNose = flat EndMill). T3 done (App/SimulatorCamera.cs, SimulatorView.cs; MaterialSimulator.CurrentTool added; AllowUnsafeBlocks in App csproj). Next: T4.

## Subagents
None.

## Blockers
None.

## Next action
Start T4 per plan.md (use SimulatorView API from plan notes) (dotnet is at ~/.dotnet; simulator API in MaterialSimulator.cs). Each task close: tests pass, specs (T5 at end), update plan.md/active_task.md, commit, compact.
