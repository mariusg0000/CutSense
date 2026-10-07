# Active Task

Status: in progress (go received 2026-10-07: D1 yes, D2 yes, D3 ok, commit after each task)

## Task
Implement phase P1 of CamAll (C# / .NET 8, Avalonia, OpenGL, Clipper2) from `specs/design/`. The previous task (specifications) is completed; its plan is archived in `plan-specs-archive.md`.

## Class and plan
- Class: feature / architectural change, full Workflow (Implement, Test, Specify). Design is done and approved as specification.
- Plan: `plan.md` (milestones M0 to M9, tasks T0 to T22), approved. Decisions: D1 SDK installed per user (done), D2 git initialised, commit after each task, D3 engine first, UI at M7.

## Workflow stage
Implement/Test per task; Specify at milestone end. T0 to T20 done.

## Resources
- Subagents: none yet.
- Environment: .NET SDK 10.0.401 in `~/.dotnet` (PATH export needed per shell); git repo on branch main; 16 cores, x86_64 Linux. Solution file is `CamAll.slnx`.

## Next action
T21 acceptance scenarios 1-5 and 9 end to end (headless golden files, Xvfb screenshots), packaging script, warning cleanup, toolpath view filter, direction arrows/tab rendering. T20 done (no check-for-new-version, no WorkerThreads: engine is single-threaded).

## T21 progress (usage limit reached)
- Done: TreeCommands, PointCommands, TreeCommandTests, AcceptanceTests (scenarios 2-5, 9), tree context menu, F2 rename, MOP clipboard, Paste format (Shift+Ctrl+V), Draw - Point List menu. Verified under Xvfb.
- Left: Draw - Point List dialog run not GUI-checked; MOP drag reorder (context Move up/down exist); toolpath view filter extras, direction/tab/start markers; packaging script; warning cleanup; T22 Specify (Implemented docs, decisions, specs.md, project-context "Current state").
