# CutSense

[![CI](https://github.com/mariusg0000/CutSense/actions/workflows/ci.yml/badge.svg)](https://github.com/mariusg0000/CutSense/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)
[![Avalonia 12](https://img.shields.io/badge/Avalonia-12-8B5CF6)](https://avaloniaui.net/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Linux%20%7C%20Windows-lightgrey)]()

**CutSense** is a desktop CAD/CAM application that turns 2D geometry into
CNC gcode. Draw or import a design, define machining operations (MOPs), inspect
the generated toolpaths, simulate the cut, and export controller-ready gcode
through a macro-based post processor.

**CutSense is AI-driven by design.** It was conceived from the outset as a
CAD/CAM application an AI agent operates, with the human supervising in the
GUI — not the other way round. A built-in MCP server runs whenever the app
runs (loopback only) and lets an external LLM agent edit the open document
live, through the same commands and validation as the GUI. Every agent
change is a single undoable step, and the human keeps the last word: saving
and gcode output are never chosen or seen by the agent.

The agent interface is engineered to be cheap to operate — low context usage
is a design requirement, not an afterthought. Clients learn the workflow
from the server `initialize` instructions, self-describing tool schemas and
a `describe` discovery tool (property names, units, allowed values, defaults
and ready-to-use examples), so no trial-and-error calls are needed to learn
the API. Reads are paged and available at summary/medium/full detail, edit
results report the affected bounding box and a capped summary instead of
forcing a re-read, and entity references compress to ranges
(`entity:1..1032`) in both directions — a 1,032-entity result no longer
costs ~52 KB of `entity:N` lines. Agents can also generate geometry with a
script and pass it as a JSON file instead of inlining hundreds of entities,
see the drawing through an offscreen annotated screenshot (own camera,
coordinates, scale bar, entity IDs) or `render_svg` for text-only clients,
and check lengths, areas and MOP readiness with `measure`/`validate` — all
without burning context on toolpath logs or gcode text, which the agent
never receives.

CutSense is an independent CAD/CAM implementation, with its own native
`.cts` document format, its own UI, and specifications written in its own
wording.

![CutSense Design stage showing an A3 drawing sheet with a flange plate, dimensions and title block](images/cutsense-a3-demo.png)

## Highlights

- **2D CAD core** — layers, polylines, circles, arcs, splines, text, regions,
  point lists, groups, transforms, arrays, offsets, booleans, and fillets.
- **2.5D machining** — Profile, Pocket, Drill, Engrave, and V-Carve (Simple and
  Advanced, with inlay support), with lead-in/out moves and holding tabs.
- **Toolpath preview and material-removal simulator** — inspect toolpaths in
  the simulator view, then play back a 2.5D heightmap simulation generated from
  the gcode itself.
- **Macro-based post processor** — sections, options, number formatting, line
  numbering, and rotary (4th-axis) wrapping produce deterministic gcode:
  regenerating the same drawing yields byte-identical output apart from date
  macros.
- **Libraries and presets** — tool and preset libraries in a system folder;
  MOP parameters resolve through *own value > preset > auto > schema default*.
- **Import / export** — DXF, STL, RAW, STEP, Gerber/Excellon, gcode
  (NC File back-plotting), STL and DXF export, and PDF printing.
- **Extensibility** — C# scripting entities via Roslyn, menu-command plugins
  from .NET assemblies, and optional nesting (grid, iso-grid, manual,
  point-list).
- **AI-driven agent interface** — a built-in, loopback-only MCP server
  (always on while the app runs; 127.0.0.1 only) lets an external LLM agent
  work on the open document live through 22 dedicated CAD and CAM tools
  (see [MCP server](#mcp-server)). The tools are optimized for low context
  usage: server instructions and a `describe` tool teach the API without
  trial calls, reads are paged with selectable detail, references compress
  to ranges, bulk geometry can be passed as a JSON file, and an offscreen
  annotated screenshot / `render_svg` lets the agent see the drawing. Tools
  use the native file's JSON names and references, run through the same
  commands and validation as the GUI, and each change is one undoable agent
  step (toolpath generation, posting and library management excepted). The
  agent never sees or writes gcode text — `post` returns only the output
  path, line count, warnings and metrics, and a human confirms save paths.
- **Headless CLI** — generate gcode from a saved drawing without the UI, for
  batch posting and tests.

## MCP server

The MCP server starts with the main window and is always on while the app runs,
listening on loopback only. Default endpoint: `http://127.0.0.1:21345/` — the
port (21345 by default) is configurable in settings (`AgentServerPort`, applied
at the next start); if the port is taken, a warning is logged and the app
continues without the server. `initialize` returns usage instructions for the
client. Connect e.g. Claude Code with:

```bash
claude mcp add --transport http cutsense http://127.0.0.1:21345/
```

Security: loopback only (bound to 127.0.0.1/localhost; non-local `Host`/`Origin`
headers are rejected) and no token or other authentication — any local process
can call it while the app runs, so treat it as trusted-local only.

Tools (22):

- Read-only: `get_document`, `list_entities`, `get_object`, `list_library`,
  `describe` (property names, kinds, allowed values and defaults for an object
  or a creatable entity/MOP type), `measure`, `validate`, `render_svg` (SVG of
  visible entities, optionally with toolpaths, for text-only clients),
  `screenshot` (offscreen PNG with its own camera; the user's view is unchanged).
- Changes: `create_entities`, `set_properties`, `edit_entities`, `organize`,
  `delete`, `import_file`, `create_mop`, `tabs`, `manage_library`,
  `generate_toolpaths`, `post` (writes gcode to the stored or application-chosen
  output file and returns only path, line count, warnings and metrics — never
  gcode text; for an unsaved document a human confirms the save path),
  `show` (selects entities in the GUI and zooms to them), `undo_agent_step`.

The read tools are deliberately context-frugal: `list_entities` is paged
with summary/medium/full detail, per-entity detail in `measure` and
mutation results is capped at 20, `render_svg` refuses more than 1000
visible entities rather than flooding the client, and every reference list
compresses consecutive IDs to `entity:A..B` ranges that all tools also
accept as input. Writes forgive the forms agents naturally generalize —
`[x,y]` points, any spelling of property names — and errors pinpoint the
offending entity and the expected form, so a correction usually takes one
round trip.

## Workflow

1. **Design** — draw geometry, or import DXF / mesh / STEP / Gerber / bitmap.
2. **Machining** — group MOPs into Parts, pick tools and presets, generate
   toolpaths, and inspect or simulate them.
3. **Preview & Export** — review the exact gcode before writing it to disk.

```text
Drawing ──< Layers ──< Entities
   │
   └──< Machining ──< Parts ──< MOPs ──> Toolpaths ──> Post processor ──> G-code
```

## Quick start

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Linux or Windows (x86-64)

### Run from source

```bash
git clone https://github.com/mariusg0000/CutSense.git
cd CutSense
./run.sh            # Linux; or:
dotnet run --project src/CutSense.App
```

### Build and test

```bash
dotnet build CutSense.slnx
dotnet test CutSense.slnx
```

The test suite (662 tests) covers the document model, geometry kernel,
toolpath generators, and golden gcode output, and runs headless — no display
required.

### Publish self-contained builds

```bash
./publish.sh        # writes dist/linux-x64 and dist/win-x64
```

### Command line

```bash
dotnet run --project src/CutSense.Cli -- post plate.cts -o plate.nc
dotnet run --project src/CutSense.Cli -- post plate.cts -o -   # to stdout
```

## Architecture

```mermaid
flowchart TD
    App["CutSense.App<br/>Avalonia UI: Design / Machining / Preview and Export"]
    Cli["CutSense.Cli<br/>headless gcode posting"]
    Core["CutSense.Core<br/>document model · geometry kernel · CAM engines<br/>post processor · scripting · plugins"]
    App --> Core
    Cli --> Core
    Core -->|Clipper2| Geom["2D offsets &amp; booleans"]
    Core -->|SkiaSharp| Text["text outlines &amp; bitmaps"]
    Core -->|Roslyn| Script["C# script entities"]
```

| Project | Role |
| --- | --- |
| `src/CutSense.App` | Avalonia 12 desktop UI — three stages, customizable toolbox, Project/Properties panels, Ctrl+K search, OpenGL simulator view |
| `src/CutSense.Core` | UI-free logic: document model, engines, session, scripting host, plugin loader, MCP agent server |
| `src/CutSense.Cli` | Headless entry point (`cutsense post <file.cts>`) |
| `tests/CutSense.Tests` | xUnit tests for Core, including deterministic gcode scenarios |

Design rules worth noting:

- **Layered, UI-free core.** The Avalonia app and the CLI both drive the same
  Core library, so a document can be loaded, machined, and posted without a
  display — which is how the test suite works.
- **Deterministic files.** Native drawings, libraries, and configuration are
  UTF-8 JSON with a format version and stable key order; saves diff cleanly,
  and unknown properties survive a round trip.
- **Robust 2D geometry.** Polygon offsetting and booleans use Clipper2 rather
  than a hand-rolled kernel; the V-Carve skeleton (medial axis) is an own
  implementation in Core.
- **AI-driven, human-supervised.** The UI-free session layer is the shared
  contract: the GUI, the headless CLI, the test suite and the MCP tools all
  drive the same commands. Further development is steered the same way —
  new capabilities are designed as agent-operable tools first, with the GUI
  as the human's supervision and inspection surface.

## Specifications

Behavior is specified module by module in [`specs/`](specs/specs.md) — one
living document per subject across CAD, CAM, gcode, IO, UI, platform, and more.
Marks show intent vs. reality: `[X]` implemented, `[~]` partial, `[ ]` planned,
`[P]` postponed. Current code is the authority where specs lag it.

Delivery is phased: **P1** (2D core and 2.5D machining), **P2** (bitmaps,
STEP/Gerber, printing, speeds & feeds), and **P3**
(extensions such as the experimental lathe operation, nesting, rotary wrapping,
NC File back-plotting, scripting, plugins, and the simulator).

## Third-party components

See [`THIRD-PARTY.md`](THIRD-PARTY.md) and
[`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md) for dependency and icon
attribution (Clipper2, Material Design Icons, and others).

## License

MIT — see [`LICENSE`](LICENSE).
