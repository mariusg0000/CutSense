# Gcode output

WHAT: Macro-based post processor and gcode production for the enabled MOPs, one Part, or one MOP.
HOW: `GcodeProducer.Produce` generates each MOP's toolpath, skips MOPs with errors (with a message) and passes the jobs to `GcodePost`, which expands the post file macros. Output is deterministic for the same input and clock.

## Scope

P1 delivered. Post files are edited externally (Tools - Edit post in text editor); `ReloadPosts` re-reads them.

## Behavior and Contracts

- Built-in default posts exist; user posts are loaded from the system folder. Number formatting, tool changes, canned cycles and comments follow the post file.
- A V-Carve MOP with a Flat Clearing Tool produces two jobs (V pass, then the flat tool after a tool change).
- Gcode destination (file, clipboard, editor) is chosen by option; backups are kept per File Backups.

## References

- `src/CutSense.Core/Post/`, `src/CutSense.Core/Session/GcodeDestination.cs`, `src/CutSense.App/MainWindow.Files.cs`
- Design: [gcode-output.md](../design/gcode-output.md), [gcode-postprocessor.md](../design/gcode-postprocessor.md)
- Tests: `PostTests.cs` (scenario 1 plate)

## Rotary wrap (P3)

- Post options `Rotary Wrap`, `Axis Of Spin` (X or Y) and `Rotary Axis` (register letter). With wrap on, every move of a MOP is written as lines (arcs are flattened) and the unrolled coordinate (Y for spin about X, X for spin about Y) becomes the rotary angle in degrees, arc length / radius, radius = the MOP's Stock Surface; that linear register is omitted. Z is unchanged.
- Shipped `RotaryX` (spin X, axis A) and `RotaryY` (spin Y, axis B) posts add the rotary register to their Moves.
- Gaps: drill cycles and Script moves are not wrapped; the 2 x PI x radius width limit is not checked; a long line is interpolated linearly in the angle, not subdivided.
- Source: `src/CutSense.Core/Post/GcodePost.cs` (`WriteMove`), `src/CutSense.Core/Post/DefaultPosts.cs`.
