# Active Task

Status: in progress (go received 2026-10-07: D1 yes, D2 yes, D3 ok, commit after each task)

## Task
Implement phase P1 of CamAll (C# / .NET 8, Avalonia, OpenGL, Clipper2) from `specs/design/`. The previous task (specifications) is completed; its plan is archived in `plan-specs-archive.md`.

## Class and plan
- Class: feature / architectural change, full Workflow (Implement, Test, Specify). Design is done and approved as specification.
- Plan: `plan.md` (milestones M0 to M9, tasks T0 to T22), approved. Decisions: D1 SDK installed per user (done), D2 git initialised, commit after each task, D3 engine first, UI at M7.

## Workflow stage
Implement/Test per task; Specify at milestone end. T0 to T7 done.

## Resources
- Subagents: none yet.
- Environment: .NET SDK 10.0.401 in `~/.dotnet` (PATH export needed per shell); git repo on branch main; 16 cores, x86_64 Linux. Solution file is `CamAll.slnx`.

## Next action
T8 lead moves + tabs (+ Corner Overcut, see plan.md open item): read specs/design/cam-toolpath-features.md. Toolpath model is in Cam/Toolpath.cs (PathWriter linking), generator pattern in Cam/ProfileGenerator.cs. Open item to raise with the user: text outline/font engine placement (see plan.md).
