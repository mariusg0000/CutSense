# MCP agent interface: compact ref lists, entities from file, glyph fallback

## Request
User (Romanian): "implementeaza toate 3" — the three improvements proposed from the analysis of an Opus 5.5 agent session that redrew a hand-drawn schematic (1032 entities) by generating a DXF with Python and importing it: (1) compress created/removed entity reference lists, (2) create_entities from a JSON file path, (3) per-character font fallback for Text.

## Decisions
- Previous uncommitted change (tolerant points, created order, screenshot labels) committed separately before this plan (cb64de4, 4f408be).
- Blaze client fix dropped: client source is `/mnt/DATA/Work/AI/PROJECTS/BlazeAI/assets/mcp_client.py`, already being changed there (enums, `tools <tool>`).
- Compact ref lists: lossless; runs of 3 or more consecutive ascending entity IDs in list order become one string `entity:A..B`; shorter runs stay single refs; list order unchanged (no sorting), so created order mapping still holds after expansion. Applies to every entity reference list the agent tools return. Inputs taking entity references accept the same range form (round trip, as for property names).
- create_entities path: alternative to inline `entities` for script-generated geometry, same parsing/validation/atomicity; file root is the entities array. Mirrors import_file path handling (no new restrictions).
- Glyph fallback: only for non-control code points whose glyph is missing in the chosen typeface; line metrics stay those of the chosen typeface; no fallback found keeps current behavior (.notdef glyph). Fallback typefaces cached like existing `Typefaces` (typeface objects are kept, not disposed).
- Project status development: no compatibility for the old list form.

## Tasks
### [ ] 1. Compact entity reference lists — ranges in results, range form accepted in inputs
- Scope: `src/CutSense.Core/Agent/CadTools.cs` (`Changes`, organize results `moved`/`members`, `Entities`, `Delete`), `src/CutSense.Core/Agent/ReadTools.cs` (`RefId` users: list_entities filter ids, group `members`, any other `$"entity:{..}"` list in results), `src/CutSense.Core/Agent/McpServer.cs` (`Instructions`), tool and parameter descriptions mentioning entity lists; tests `tests/CutSense.Tests/AgentCadToolsTests.cs`, `AgentSessionTests.cs` (instructions literal), read tool tests as needed. Out: user_changes diff format, `affected` (already capped at 20), non-entity refs (group:, layer:, mop:).
- One helper formats an entity ID sequence: runs of >= 3 consecutive ascending IDs (next = previous + 1) in list order → `entity:A..B`; others `entity:N`. One helper expands inputs: `entity:A..B` (A <= B) → A..B; malformed range (A > B, non-numeric) → ArgumentException naming the value. Inputs: every parameter taking entity IDs or entity refs (edit_entities/organize/show/measure/render_svg/screenshot `ids` via `CadTools.Entities`, list_entities filter `ids`, delete `refs`). Missing entity inside a range → existing missing-entity error naming that entity.
- Instructions: one sentence (verbatim text chosen in contract) stating the range form in results and inputs.
- Acceptance: create 1032 entities → created == ["entity:A..B"]; create 2 → two single refs; IDs [1,2,3,5,7,8,9,10] → ["entity:1..3","entity:5","entity:7..10"]; delete of a layer with 1032 entities → removed one range; organize group/move_to_layer large sets → ranges; delete refs ["entity:3..5"] deletes 3 entities; edit_entities move ids ["entity:3..5"] moves 3; list_entities filter ids with range; "entity:5..3" → error; range including a missing ID → missing-entity error, nothing changed; created order test (input order) still passes after expanding ranges.
- Specs: agent-mcp.md "CAD tools", "Mutation feedback and document overview", "Server and transport" (references), "Server instructions".

### [ ] 2. create_entities from a JSON file (depends on 1)
- Scope: `src/CutSense.Core/Agent/CadTools.cs` (`CreateEntities`, registration), `src/CutSense.Core/Agent/McpServer.cs` (`Instructions`); tests `AgentCadToolsTests.cs`, `AgentSessionTests.cs`.
- Parameter `path` (string): UTF-8 JSON file whose root is an array of entity objects, same format as `entities`. Exactly one of `entities` and `path`; both or neither → error. Missing file → `No file <path>.` (as import_file). Invalid JSON or non-array root → error naming the path. Per-entity errors keep the `entities[i] (type):` prefix; Script → blocked; nothing created on any error; `layer` works with path; result identical in shape to inline.
- Instructions: workflow hint to write many generated entities to a JSON file and call create_entities{path} (verbatim text chosen in contract).
- Acceptance: file with 3 entities → ok, 3 created, bbox; file with bad point at index 2 → error prefixed `entities[2] (...)`, nothing created; Script in file → blocked; both entities and path → error; neither → error; nonexistent path → `No file`; invalid JSON → error with path; root object → error; schema: `entities` no longer required, `path` described.
- Specs: agent-mcp.md "CAD tools", "Server instructions".

### [ ] 3. Per-character font fallback for Text
- Scope: `src/CutSense.Core/Model/TextOutline.cs` (`Convert`, typeface resolution); tests in the existing text outline tests file (worker locates) or new `tests/CutSense.Tests/TextOutlineTests.cs`.
- Per line, by code point (surrogate pairs as one): glyph from chosen typeface; if glyph id 0 and code point not control → `SKFontManager.Default.MatchCharacter(family, style, null, codepoint)`; if it returns a typeface with that glyph → path and advance from a font of that typeface at the same em size; else unchanged (.notdef). Advances (with CharSpace) and alignment width include fallback glyphs. Ascent/descent/line distance from the chosen typeface only. Fallback typefaces cached by (family, bold, italic, code point).
- Acceptance: text without missing glyphs → outlines identical to before (existing tests pass); for a code point missing in the default typeface and found by MatchCharacter (test picks e.g. U+4E2D or U+2212 and computes the fallback at test time), outline of the text equals the outline of the same text with Font set to the fallback family (same polylines); if MatchCharacter finds nothing, outline equals current behavior; mixed "a<missing>b" width with Center alignment centered over the total advance including the fallback glyph.
- Specs: cad/entities.md Text section.
