# CAM parameters: presets, tool selection and MOP inspector

WHAT: Defines how MOP parameters are held, inherited and edited: presets instead of CAM styles, two value states, the tool chosen from the library, the V-Carve flat clearing tool, and the MOP Inspector layout.
HOW: A MOP property is either an own value or inherited; inherited values resolve from the MOP's preset, then the computed (auto) value, then the schema default. The tool is a library reference, never a set of typed numbers. The MOP Inspector is a dedicated form built from Core row descriptions; the generic property grid remains for other objects. This document supersedes the style chain, the Default/Auto/Value states and the tool diameter/profile/vee-angle properties of [cam-styles-libraries.md](cam-styles-libraries.md), [document-model.md](document-model.md) and [cam-operations-common.md](cam-operations-common.md) where they conflict.

## Scope

MOP parameters of all operation types, the preset and tool library interaction, and the MOP Inspector. Not covered: tool library contents and properties (unchanged, [cam-styles-libraries.md](cam-styles-libraries.md)), the property grid of entities, Part, Machining and settings.

Approval (document scope): approved 2026-10-08 (user: "go, executa tot planul"); implementation approved with it. Project Status development: existing files and libraries are transformed directly, with no migration code.

## Requirements

### [X] Presets replace styles

**Description:** A **preset** is a named set of MOP values, chosen only on the MOP. Part and Machining style levels, style parents, the default style and the style library search by material are removed. Presets are grouped in preset libraries (files in the system folder). The Inspector offers **Save as preset** (the MOP's own values become a new preset) and **Update preset** (writes them into the current preset).

**Acceptance:** a MOP with preset P and an own Cut Feedrate takes every other preset value from P; Save as preset copies only the own values; Update preset changes P and the MOPs using P follow; a missing preset keeps the cached values and is flagged.

**Rationale:** the four-level style chain made it unclear where a value came from; one preset per MOP is easy to understand and covers the "same settings for many MOPs" need.

### [X] Two value states

**Description:** A property is **Own** (a value is set) or **Inherited**. Inherited resolves to the preset value, else the computed value (Stock Surface and Target Depth from the stock), else the schema default. Default and Auto merge into Inherited. An inherited field is empty and shows the value it will use as placeholder text; typing makes it Own; a marker next to the label shows Own fields, and clicking the marker or clearing the text returns it to Inherited. The resolved-value cache in the file and its conflict prompt are unchanged, so a file opens the same without the system libraries.

**Acceptance:** clearing an own field shows the preset value as placeholder; a field never shows a state menu.

**Rationale:** the Default/Auto/Value menu and reset button exposed the internal model on every field.

### [X] Tool from the library

**Description:** The MOP has a **Tool** choice listing the tools of the Machining's tool library, filtered by operation: V-Carve takes V-cutters only, Lathe lathe tools only, other operations all tools except lathe tools. A read-only info line shows diameter, profile, vee angle and flutes. Tool Diameter, Tool Profile and Tool Vee Angle are no longer properties of the MOP, and Part and Machining no longer hold tool number, diameter or profile defaults; Machining keeps the Tool Library choice. A new MOP takes the preset's tool, else the first matching tool in the library. A MOP with no tool, or a tool missing from the library, gives an error naming the problem and makes no toolpath.

**Acceptance:** a V-Carve MOP lists only V-cutters; selecting one shows its data as info; a tool number absent from the library gives "tool T<n> is not in library".

**Rationale:** a typed tool number or diameter cannot be known from a library of many tools, and diameter, profile and angle follow from the tool.

### [X] V-Carve flat clearing tool

**Description:** **Flat Clearing Tool** (None or a non-V tool from the library) replaces Flat Bottom Clearing; Same Tool is removed. With a tool chosen, the V-Carve MOP emits after the V pass a second toolpath with that tool and a tool change, at the floor depth: in Simple mode the flat areas left by the cutter-reach clamp, in Advanced mode the inset interior, for Female inlay the floor. **Flat Clearing StepOver** is a fraction of the flat tool's diameter and shows only with a tool chosen. With None and Female inlay a warning says the floor is not cleared. Flat Areas to Geometry stays as a manual alternative. Refines [cam-operations-vcarve.md](cam-operations-vcarve.md).

**Acceptance:** 20 x 40 rectangle, 90 degree V of Ø6, 3 mm end mill: the second toolpath covers (5, 20) at Z -3 and the gcode has the V tool change then the end mill's; Advanced, 30 wide, depth 3, 4 mm end mill: the clearing stays inside the 24 wide inset.

**Rationale:** clearing a floor with a V tip is inefficient and leaves a poor surface; a flat tool chosen from the library is the real workflow, and one MOP keeps the job together.

### [X] V-Carve flat clearing in depth levels

**Description:** Refines the flat clearing above. **Flat Clearing Depth Increment** (own property, shown with a flat tool chosen; 0 clears to the floor in one pass) is the stepdown of the flat tool; the MOP's Depth Increment applies to the V cutter only. With a flat tool chosen, Simple mode also runs the V cutter along the outline inset by the cutter reach at the floor depth (as Advanced does), so the sloped walls are cut. For each level at depth c (steps of the increment, then the floor, limit = floor depth, t = tan(A/2)) the material left by the V pass is the region inset by (2 * limit - c) * t; a level where it is empty is skipped, so every island starts at its own height. Tool centres at a level stay inside the region inset by c * t + tool radius (the walls are not gouged) and inside the left material widened by the tool radius. The cut-width display of the follow-up path uses the flat tool's diameter.

**Acceptance:** 20 x 40 rectangle, 90 degree V of Ø6, depth 3, 3 mm end mill, Flat Clearing Depth Increment 1: levels at Z -1, -2, -3; the level at -1 covers only the region inset by 5; centres stay within x 4.5..15.5; with increment 0 one pass at -3; a narrow island has no pass at the upper levels; the V Depth Increment does not change the clearing.

**Rationale:** a thin flat tool breaks when it removes the whole depth in one pass; the V pass already removes a cone around its path, so cutting from the surface everywhere repeats work in air. The material left is derived geometrically from the V cone (no heightmap); V cones along the skeleton inside the flat area are not subtracted, so some air is re-cut.

**Implemented:** [cam-p1-operations.md](../implemented/cam-p1-operations.md).

### [X] V-Carve Simple: Target Depth as optional limit

**Description:** In Simple mode **Target Depth** is an optional depth limit and its row is shown in both modes. The maximum depth is min(Stock Surface - Target Depth, D/2 / tan(A/2)); a Target Depth that is not below the Stock Surface (the default 0) means no limit, as before. Where the shape is wider than the limit allows, the floor is flat at the limit: the V cutter cuts the outline at that depth and a Flat Clearing Tool clears the floor in depth levels (see above). Without a flat tool and with such a flat floor a warning says it is not cleared. Advanced mode is unchanged. Approved 2026-10-08.

**Acceptance:** Simple, 90 degree V of Ø12, 20 x 40 rectangle, Target Depth -3: maximum depth 3, a flat tool passes at Z -3; Target Depth 0: maximum depth 6 as before; Target Depth -8: limited to 6 by the cutter; no flat tool with a flat floor: warning.

**Implemented:** [cam-p1-operations.md](../implemented/cam-p1-operations.md)

**Rationale:** thin material: Simple otherwise cuts as deep as the cutter reaches and goes through the stock; the outline pass and level clearing now make a limited depth in Simple geometrically correct.

### [X] MOP Inspector

**Description:** MOPs are edited in a dedicated Inspector: header with name and Enabled, a Preset dropdown with the save/update buttons, then sections in working order (Tool, Depth, the operation's own fields, Feeds and speeds) and a collapsed **More** section for the rest. Fields appear only when relevant (V-Carve: Target Depth in Advanced mode; Inlay Margin and Gap when Inlay is not None; Flat Clearing StepOver with a flat tool). Choices of two or three options are segmented buttons. Inputs are narrow, right-aligned and show units. Help is a tooltip. Labels are plain (Inlay: None / Female pocket / Male plug). Multi-selection keeps working on the common rows.

**Acceptance:** the V-Carve Inspector shows Target Depth in both modes; the Tool dropdown lists only V-cutters; there is no state menu or help box.

**Implemented:** [cam-p1-operations.md](../implemented/cam-p1-operations.md), [ui-shell.md](../implemented/ui-shell.md).

## Open Questions

None.
