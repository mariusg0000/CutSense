# Decision Summary: MOP presets, library tool and MOP Inspector

Date: 2026-10-08

## Context

The four-level style chain (operation, part, machining, default) and the Default/Auto/Value menu on every field made it unclear where a value came from. Tool diameter, profile and angle were typed numbers that could disagree with the tool library. V-Carve floor clearing with the V tip was inefficient. The project is in development status, so existing files were converted directly.

## Changes Made

- Presets (`.campresets` libraries) are chosen on the MOP only; Part and Machining style levels and tool defaults were removed.
- Two states: own or inherited (preset, then computed, then schema default).
- The tool is a library reference (`ToolNumber`), filtered by operation; diameter, profile and angle are info.
- V-Carve Flat Clearing Tool adds a follow-up toolpath with a second gcode job and tool change.
- `MopInspector` (App) built from Core `PropertyRows` replaces the generic grid for single MOPs.

## Decisions And Rationale

- One preset per MOP covers "same settings for many MOPs" with a single visible origin of inherited values.
- Merging Default and Auto into Inherited removes the state menu; a placeholder shows the value in use and a dot marks own values.
- Reading tool data from the library removes inconsistent typed numbers; a missing tool is an error rather than a guess.
- The flat tool stays in the V-Carve MOP so the job is kept together; Flat Areas to Geometry remains for a separate Pocket.
- Existing user files and libraries were converted in place after a backup, with no migration code.

See [cam-parameters-presets.md](../design/cam-parameters-presets.md) and [cam-p1-operations.md](../implemented/cam-p1-operations.md).
