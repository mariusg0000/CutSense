# Decision Summary: DXF export version

Date: 2026-10-08

## Context
Exported DXF must open in common CAD and CAM tools.

## Changes Made
The writer emits the AC1009 (R12) dialect; rotated or scaled text is written as outline polylines.

## Decisions And Rationale
AC1009 is read by nearly all tools. Text as outlines keeps appearance without font dependency. See [document-session.md](../implemented/document-session.md).
