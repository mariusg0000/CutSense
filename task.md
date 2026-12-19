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
### [X] 1. Compact entity reference lists — results write runs of >= 3 consecutive IDs as entity:A..B; every entity ID input accepts ranges

### [X] 2. create_entities from a JSON file — `path` (UTF-8 JSON array) as alternative to inline `entities`, same validation and result

### [X] 3. Per-character font fallback for Text — missing glyphs take outline and advance from a matching system font
