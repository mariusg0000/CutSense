# Decision Summary

Date: 2026-10-08

## Context

[cad-scripting.md](../design/cad-scripting.md) proposed Python (IronPython or a CPython bridge) with the language pending in [platform-architecture.md](../design/platform-architecture.md). The application is C# / .NET 10; scripts must build entities of the document model directly.

## Changes Made

Scripts are C# run by Roslyn scripting in process ([implemented](../implemented/cad-scripting.md)). A script entity stores the text; generated entities are not saved but regenerated on load.

## Decisions And Rationale

- C# over Python: the object model is already C#, so scripts need no binding layer, bridge process or extra interpreter; NuGet provides the engine. Tradeoff: users know Python better than C#, and Roslyn adds a large dependency.
- Generated entities are not saved: the script is the single source of truth and files stay small; the cost is a compile at load for each script entity.
- No sandbox: scripts are in-process .NET code like plugins; a switch disables them. Untrusted drawings can run code when opened, an accepted risk for this phase.
