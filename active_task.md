# Active Task

Status: in progress (go received 2026-10-07: D1 yes, D2 yes, D3 ok, commit after each task)

## Task
Implement phase P1 of CamAll (C# / .NET 8, Avalonia, OpenGL, Clipper2) from `specs/design/`. The previous task (specifications) is completed; its plan is archived in `plan-specs-archive.md`.

## Class and plan
- Class: feature / architectural change, full Workflow (Implement, Test, Specify). Design is done and approved as specification.
- Plan: `plan.md` (milestones M0 to M9, tasks T0 to T22), approved. Decisions: D1 SDK installed per user (done), D2 git initialised, commit after each task, D3 engine first, UI at M7.

## Workflow stage
Implement/Test per task; Specify at milestone end. T0 to T8 done.

## Resources
- Subagents: none yet.
- Environment: .NET SDK 10.0.401 in `~/.dotnet` (PATH export needed per shell); git repo on branch main; 16 cores, x86_64 Linux. Solution file is `CamAll.slnx`.

## Next action
T9 Pocket generator (read cam-operations-2d.md Pocket section, cad-entities.md region fill, acceptance-scenarios 1 and 3). Reuse Cam/Toolpath.cs PathWriter, Cam/LeadMoves.cs, Cam/ProfileGenerator.cs structure. Text outline engine decision: SkiaSharp at T15b (see plan.md). User delegated all choices: 'alege tu cea mai buna solutie, continua pana e gata aplicatia'.
