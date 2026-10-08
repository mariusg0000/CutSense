# Gcode output

WHAT: Macro-based post processor and gcode production for the enabled MOPs, one Part, or one MOP.
HOW: `GcodeProducer.Produce` generates each MOP's toolpath, skips MOPs with errors (with a message) and passes the jobs to `GcodePost`, which expands the post file macros. Output is deterministic for the same input and clock.

## Scope

P1 delivered. Post files are edited externally (Tools - Edit post in text editor); `ReloadPosts` re-reads them.

## Behavior and Contracts

- Built-in default posts exist; user posts are loaded from the system folder. Number formatting, tool changes, canned cycles and comments follow the post file.
- Gcode destination (file, clipboard, editor) is chosen by option; backups are kept per File Backups.

## References

- `src/CamAll.Core/Post/`, `src/CamAll.Core/Session/GcodeDestination.cs`, `src/CamAll.App/MainWindow.Files.cs`
- Design: [gcode-output.md](../design/gcode-output.md), [gcode-postprocessor.md](../design/gcode-postprocessor.md)
- Tests: `PostTests.cs` (scenario 1 plate)
