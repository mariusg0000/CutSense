# Plan: Free View in the CAD and CAM viewport

Objective: Free View mode of `ViewportControl` (one control serves CAD and CAM). Design: `specs/design/ui-viewport.md` ("Free View mode", `[ ]`). Approved 2026-10-08 ("go").

Env: `export PATH=$PATH:~/.dotnet`; never `pkill -f`. Project Status development. `malz_cad6.pdf` stays untracked.

## T1 Free View  [ ]
- `ViewportControl`: FreeView flag; while on: left drag = `Camera.Rotate(dx*0.5, dy*0.5)`, middle or Shift+left drag = pan, wheel zoom; selection/drawing/editing gestures disabled. Leaving keeps orientation.
- Toggle: button in `ViewTools` (MainWindow.Overlays.cs), Ctrl+K command, F key.
- Test if feasible without UI; verify: build + full suite via test-runner.
- Specs: `ui-viewport.md` mark `[X]`, add Implemented (existing implemented doc for viewport), `specs.md` if needed.

## Process
Task close: tests pass, specs, update plan.md and active_task.md (Status: completed), commit on main.
