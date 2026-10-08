# Active Task

Status: in progress

## Request
Material removal simulator (heightmap, OpenGL, from gcode, animated, free + axis rotation). Approved 2026-10-08 ("go, executa tot planul"). Scope and tasks: `plan.md`; design: `specs/design/cam-simulator.md`.

## Workflow stage
T1 done (Move.Line/Tool; Parse(..., expandCycles) expands G81/82/83; default Parse unchanged). Next: T2.

## Subagents
None.

## Blockers
None.

## Next action
Start T2 per plan.md (use NcInterpreter.Parse(..., expandCycles: true); dotnet is at ~/.dotnet). Each task close: tests pass, specs (T5 at end), update plan.md/active_task.md, commit, compact.
