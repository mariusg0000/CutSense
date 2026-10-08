# Decision Summary: V-Carve Simple and Advanced modes

Date: 2026-10-08

## Context
V-carved letters with a Target Depth limit got a flat floor and rounded, non-straight edges where strokes were wider than the limit allows. Users still need a fixed depth sometimes.

## Changes Made
- New MOP property `VCarveMode` (Simple default, Advanced).
- Simple follows the skeleton at R / tan(A/2) limited only by the cutter reach, with a warning when a stroke is wider.
- Advanced cuts the outline inset by d*tan(A/2) at Target Depth, uses skeleton depth for thinner strokes and corner branches to the outline; the inset region is exposed through Flat Areas to Geometry for a Pocket with a flat end mill.

## Decisions And Rationale
- Dropping the Target Depth clamp in Simple keeps the cone touching both edges, so edges stay on the outline.
- A fixed depth is provided by Advanced, where the geometry makes the top edge fall on the outline regardless of stroke width.
- Clearing the interior with a separate flat tool gives a better floor than the V tip and reuses the existing Pocket flow instead of adding clearing logic to the MOP.
- Inlay modes are unchanged.

See [cam-operations-vcarve.md](../design/cam-operations-vcarve.md) and [cam-p1-operations.md](../implemented/cam-p1-operations.md).
