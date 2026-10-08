# Decision Summary: agent access through an in-application MCP server

Date: 2026-10-08

## Context

An external LLM agent must edit the open document live while the user keeps working, and gcode must come only from the application, never from the model.

## Changes Made

- MCP server over loopback HTTP in `CutSense.App`, tools in `CutSense.Core/Agent`, stable IDs for parts, MOPs and layers, a snapshot diff, `AgentPolicy`, an Agent panel. See [platform-agent-mcp.md](../implemented/platform-agent-mcp.md).

## Decisions And Rationale

- Change detection returns the user's diff instead of the next tool result (`user_changes`): no acknowledgement tool and no push channel; a dropped response keeps the snapshot, so the diff is not lost.
- Loopback bind plus Host/Origin check and no token: client setup is one command; web pages cannot reach the server.
- Stable IDs keep a rename from showing as delete plus add and keep references valid.
- Gcode exclusion by blocking free-text properties and script/NC File creation, enforced in tools, so no agent path reaches the output; `post` returns statistics only.
- Calls run on the UI thread through the same commands as the GUI: identical results, one undo step each; generation runs in the background and is stored without an undo step.
- Library edits are not undoable, so results and the Agent panel keep the previous values.
- The Save dialog for an unsaved document is opened by the application; the agent never chooses a path.
