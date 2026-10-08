# Active Task

Status: in progress

## Request
Material removal simulator (heightmap, OpenGL, from gcode, animated, free + axis rotation). Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-simulator.md`.

## Workflow stage
T1 done (Move.Line/Tool; Parse(..., expandCycles) expands G81/82/83; default Parse unchanged). T2 done (Cam/Simulation/StockHeightmap.cs, MaterialSimulator.cs: SimTool, AdvanceTo, TakeDirty, RapidHits, MissingTools, ResolveTool; BullNose = flat EndMill). T3 done (App/SimulatorCamera.cs, SimulatorView.cs; MaterialSimulator.CurrentTool added; AllowUnsafeBlocks in App csproj). T4 done (App/MainWindow.Simulator.cs; Sim tab, sim.open; verified by screenshots). Next: T5.

## Subagents
None.

## Blockers
None.

## Next action
Start T5 per plan.md: specs/implemented/cam-simulator.md, decision record, specs.md, project-context.md, mark design [X]. Then Status: completed and commit. Each task close: tests pass, specs (T5 at end), update plan.md/active_task.md, commit, compact.
