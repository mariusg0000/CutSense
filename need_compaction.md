# Compaction instructions

## Keep
- Rules: telegraphic chat, English code/commits, commit trailers (Co-Authored-By Sonnet 5.5 + Claude-Session URL), one commit per task, compact between tasks.
- Env: PATH=$HOME/.dotnet:$PATH; tests `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1` + grep; GUI via /tmp/claude-1000/gui/start.sh, shot.sh, xdotool on DISPLAY=:99; theme via /tmp/claude-1000/sys/settings.json; never pkill -f CamAll.App.
- Next: U6 then U7 (specs workflow), then P2 remainder, P3 (plan.md).

## Condense
- U1-U5 done and committed; U5 added MainWindow.Overlays.cs (palette, view controls, HUD).

## Drop
- Tool output, file contents, screenshots, logs.

Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
