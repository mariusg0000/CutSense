# Gcode output

WHAT: Produce gcode files from enabled Parts/MOPs, resolve destination and file name, store chosen paths, write atomically with backups, report generation diagnostics.
HOW: `GcodeProducer.Produce` generates each MOP toolpath in tree order and passes jobs to post processor ([postprocessor.md](postprocessor.md)); `GcodeDestination.Resolve` resolves stored Out File or save-dialog prompt; `MainWindow.ProduceGcode` writes file. Operations produce toolpaths: [../cam/](../cam/); document/config options: [../document/document.md](../document/document.md), [../config/config.md](../config/config.md).

## Scope

- In scope: production scopes, destination, naming, storage, writing, Machining gcode properties, diagnostics, external edit of produced file.
- Out of scope: post file sections/macros/rotary wrapping ([postprocessor.md](postprocessor.md)); MOP toolpath generation ([../cam/](../cam/)); toolpath display ([../ui/viewport.md](../ui/viewport.md)); NC File semantics ([../cam/backplot.md](../cam/backplot.md)).

## Constraints

- Deterministic for identical input, settings, post processor, and clock; `$date` macro varies with clock.
- Delivered destination is file only. Preview text shown in app is not clipboard destination; external editor is separate Edit gcode command.
- Part and MOP scope files include post file header and footer; each file stands alone.
- Whole-drawing produce from main window uses current preview result; Part/MOP produce generates jobs in producer.

## Requirements

### [X] Produce whole drawing, one Part, or one MOP in tree order
Enabled Parts/MOPs walked in tree order; Part scope only its enabled MOPs; MOP scope only that MOP. MOP with `Error:` generation warning skipped with `"<MOP>: skipped because of an error."`; other MOPs still output. Follow-up job appended after main job where generator supplies one, e.g. V-Carve flat-clearing pass. Whole-Part scope expands nesting copies at nest placements; nesting semantics in [../cam/nesting.md](../cam/nesting.md).
Sources: `src/CutSense.Core/Post/GcodeProducer.cs` (`Produce`)
Sources: `src/CutSense.Core/Session/Workspace.cs` (`ProduceGcode`)

### [X] Destination: stored Out File, prompt policy, drawing-folder relative paths
Part Out File wins for Part and MOP scope; Machining Out File only whole-drawing scope. Relative stored path resolved against drawing folder. Save dialog asked when no stored path for scope, `OutFilePrompt.Always`, or `OutFilePrompt.IfExists` and file exists. `Never` overwrites stored path without asking. Dialog start folder order: Part Out File folder, Machining Out File folder, drawing folder, last folder; non-existing folders skipped.
Sources: `src/CutSense.Core/Session/GcodeDestination.cs` (`Resolve`)

### [X] Suggested file name by scope
Drawing name + `.Part` for Part scope + `.Mop` for MOP scope + configured `DefaultGcodeExtension`; blank drawing name gives `Untitled`.
Sources: `src/CutSense.Core/Post/GcodeProducer.cs` (`SuggestedName`)
Sources: `src/CutSense.Core/Session/Options.cs` (`DefaultGcodeExtension`)

### [X] Dialog-chosen path stored for Machining and Part scopes
Choosing path in save dialog during whole-drawing produce stores Machining Out File; during Part produce stores Part Out File. Last browsed folder updated.
Sources: `src/CutSense.App/MainWindow.Files.cs` (`ProduceGcode`)
Sources: `src/CutSense.App/MainWindow.Files.cs` (`StoreOutFile`)

### [ ] MOP-scope chosen path storage
Description: MOP scope has no stored Out File field; `StoreOutFile` does not store MOP-scope chosen path, so next MOP produce asks again or falls back to Part path.
Acceptance: Choose path for MOP produce; rerun same MOP produce without changes and applied prompt policy reuses path; whole-drawing and Part storage unchanged.

### [X] Atomic UTF-8 write with rotated backups
Writes UTF-8 without BOM to `"<path>.tmp"`, rotates existing target backups by configured count, moves temp file over target.
Sources: `src/CutSense.Core/Post/GcodeProducer.cs` (`Write`)

### [X] Machining gcode properties stored and editable
Machining and Part properties present: Out File; Machining Post Processor (blank = default post), Post Processor Macros, Custom File Header/Footer, Arc Center Mode, Fast Plunge Height (default `-1`), Velocity Mode (default `Default`), Number Format (blank = post pattern), Inner/Outer Tab Scale; Part Out File and Part Machining Origin override. Rebuild Toolpath Before Post property exists with `Always` default; enforcement in next requirement incomplete.
Sources: `src/CutSense.Core/Model/Machining.cs` (`Machining`)
Sources: `src/CutSense.Core/Model/Machining.cs` (`RebuildMode`)

### [ ] Rebuild Toolpath Before Post enforcement
Description: `Always`/`Prompt`/`IfNeeded` stored and shown, but no prompt or changed-since-generation branch in producer; Part/MOP produce always regenerates, whole-drawing main-window produce uses current preview result.
Acceptance: `Prompt` asks before posting, No uses last generated toolpaths; `IfNeeded` skips regeneration when unchanged and regenerates after relevant drawing or machining change.

### [X] Diagnostics: skipped error MOPs, warnings, estimates
Generation warnings collected per MOP; post warnings collected. `Error:` MOP skipped and named; non-error warnings do not block output. Posting warnings logged as Error/Warning; generation warnings logged with MOP, length/time statistics at Diagnostic Level 2.
Sources: `src/CutSense.Core/Post/GcodeProducer.cs` (`Produce`)
Sources: `src/CutSense.Core/Session/Workspace.cs` (`ProduceGcode`)
Sources: `src/CutSense.Core/Session/Options.cs` (`DiagnosticLevel`)

### [X] Edit gcode in external editor
Edit gcode opens last produced file, else Machining-level resolved Out File, in configured `GcodeEditor`; missing file shows info dialog. No Part/MOP-level edit command.
Sources: `src/CutSense.App/MainWindow.Files.cs` (`EditGcode`)

### [ ] Browse gcode folder
Description: Machining context command opens folder containing Machining output file in system file browser.
Acceptance: With stored Machining Out File, Browse gcode folder opens its folder; no file shows message instead of error.

### [P] Built-in syntax-colouring gcode viewer
Description: Optional in-app viewer with syntax colouring for produced gcode.
Acceptance: Produced file opens in built-in viewer with coloured codes and remains editable through external editor command.
Reason: Postponed — optional P3 viewer not built; external editor delivered above.

### [P] External simulator or sender after posting
Description: Post-build command starts external simulator/sender after file written; stock data passed through post stock macros.
Acceptance: Configured command runs after write with output path substituted.
Reason: Postponed — mechanism belongs to [postprocessor.md](postprocessor.md) and is absent there; simulator consumes preview gcode in [../cam/simulator.md](../cam/simulator.md).
