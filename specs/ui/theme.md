# Theme

WHAT: Three application themes (Dark default, Warm, Cool) defined by one exact semantic token set in Core `Palette`, applied to Avalonia resources, with WCAG AA contrast, shared control styling in `Styles.axaml`, embedded Material Design Icons, and a common dialog frame.
HOW: `src/CutSense.Core/Session/Palette.cs` (pure token data, testable without UI toolkit) + `src/CutSense.App/Theme.cs` (`ThemeService.Apply`, `Use(property, token)`) + `src/CutSense.App/Styles.axaml` + `src/CutSense.App/Icons.cs` + `src/CutSense.App/Dialogs.cs`. Theme choice stored in `Options.Theme`, applied immediately and persisted; switch available in header/settings menu (see [workspace.md](workspace.md)).

## Scope

- In scope: theme list and switching, semantic token set, view colour tokens and per-option overrides, contrast rules, control styling/density, icons, dialog frame.
- Out of scope: header/stage layout ([stages.md](stages.md)), view rendering behaviour ([viewport.md](viewport.md)), options persistence mechanics ([../config/config.md](../config/config.md)).

## Constraints

- View background dark in all themes (Dark, Warm umber, Cool blue-slate gradients of dark hues); no light view background.
- Tokens defined in Core `Palette`, not duplicated as XAML raw colours; UI consumes token brushes only.
- Minimum contrast: text 4.5:1, icons/borders/focus ring/status colours 3:1 against their surfaces.

## Requirements

### [X] Themes Dark, Warm, Cool; Dark default

`Theme` enum Dark/Warm/Cool. Default Dark. Selecting theme applies immediately (`ThemeService.Apply`, requested variant Light/Dark for toolkit chrome) and persists via `Options.Theme`.
Sources: `src/CutSense.Core/Session/Palette.cs` (`Theme`)
Sources: `src/CutSense.Core/Session/Palette.cs` (`Palette`)
Sources: `src/CutSense.App/Theme.cs` (`ThemeService`)
Sources: `src/CutSense.Core/Session/Options.cs` (`Theme`)
Rationale: Shell-theme decision — three themes via token palettes, view background dark in all themes; code-built UI with token brushes.

### [X] Exact semantic token set

Every theme defines same 34 tokens: Surfaces Background, Surface, SurfaceRaised, Overlay, Border, Divider; Text, TextMuted, TextDisabled, TextOnAccent; Accent, AccentHover, AccentPressed, AccentSubtle, Hover, FocusRing; Success, Warning, Error, Info; View tokens ViewBackground, ViewGrid, ViewGridMajor, ViewText, ViewSelection, ViewHover and remaining View* tokens (14 View tokens total in `Palette.Tokens`). Token set asserted exact by test.
Sources: `src/CutSense.Core/Session/Palette.cs` (`Tokens`)
Sources: `tests/CutSense.Tests/PaletteTests.cs` (`PaletteTests`)
Rationale: Shell-theme decision — one token table in Core, same keys per theme, contrast testable without toolkit.

### [X] WCAG AA contrast enforced by tests

Text and TextMuted >= 4.5:1 on Surface/SurfaceRaised/Overlay; TextOnAccent on Accent >= 4.5:1; Border, Accent, FocusRing, Success/Warning/Error/Info >= 3:1 on their surfaces. Verified for all three themes.
Sources: `tests/CutSense.Tests/PaletteTests.cs` (`PaletteTests`)

### [X] View colours dark in all themes, with option overrides

`Palette.View(options, token)` returns per-theme view colours (dark ViewBackground in Dark/Warm/Cool); non-null user colour overrides in Options (e.g. ViewBackgroundColor, ViewTextColor, ViewGridColor, ViewSelectionColor, ViewCutWidthColor, ViewStockColor, toolpath line/arc/rapid colours) win, null falls back to theme token.
Sources: `src/CutSense.Core/Session/Palette.cs` (`View`)
Rationale: Shell-theme decision — view stays dark regardless of chrome theme lightness mapping.

### [X] Control styling and density in Styles.axaml

Base font size 13 (caption 12, section heading 14 semibold). Buttons/ToggleButtons/TextBox/ComboBox corner radius 6, ContextMenu 8, min height 28, border 1. Primary button Accent bg/TextOnAccent; checked toggle AccentSubtle bg + Accent fg; subtle/secondary variants. Text inputs tabular numbers (`tnum`). Tree/List/Menu rows min 28. Focus-visible: 2px FocusRing outline on Button/ToggleButton. Disabled state dimmed via opacity. Structural classes only; colours via token brushes, padding 8px scale, splitter 1px Divider widening to Accent on hover with 6px grab area.
Sources: `src/CutSense.App/Styles.axaml` (`Button`)
Sources: `src/CutSense.App/Theme.cs` (`Use`)

### [X] Embedded Material Design Icons, monochrome

Icons from Material Design Icons (Apache-2.0, see `THIRD-PARTY-NOTICES.md`), embedded as vector path data keyed by command id in `Icons.For`; unknown id throws (fail fast). Rendered monochrome in current foreground/token colour. Icon-only buttons carry tooltip text.
Sources: `src/CutSense.App/Icons.cs` (`Icons`)
Sources: `THIRD-PARTY-NOTICES.md` (`Material Design Icons`)
Rationale: Shell-theme decision — one icon path per command id in central table, no per-window icon duplication.

### [X] Common dialog frame

`Dialogs.Frame` hosts all dialogs: 16px-margin vertical stack, optional muted description, right-aligned button row with primary button rightmost. Enter activates primary (except multiline TextBox), Esc closes. File pickers via `Dialogs.OpenFile/OpenFiles/SaveFile/Choose/Info/Ask`.
Sources: `src/CutSense.App/Dialogs.cs` (`Dialogs`)
Sources: `src/CutSense.App/Dialogs.cs` (`Frame`)

### [ ] Typography: named UI font family

Description: UI text uses named font (Inter or system UI font) explicitly in Styles, tabular numbers for numeric fields.
Acceptance: Font family set in `Styles.axaml`/App resources; numeric inputs use tnum.

### [ ] Motion limit for panel/overlay transitions

Description: Panel collapse/expand and overlay show/hide transitions complete within 120ms, no animated layout bounce.
Acceptance: Transitions defined with duration <=120ms or instant; measured on toggle.

### [ ] Ergonomics pass: hit targets >=28px everywhere

Description: All interactive targets (icon buttons, tree rows, splitter grab, menu items) at least 28px in both dimensions at default DPI.
Acceptance: Manual/keyboard audit list; exceptions documented with reason.
