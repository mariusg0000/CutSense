# Compaction instructions

## Keep
- User go (2026-10-08): "continua ce ai inceput si apoi stick to the plan"; one commit per task; chat telegraphic, code/docs/commits English; KISS; no migration code (development).
- Next: U7 (acceptance and specify) per active_task.md, then P2 remainder, then P3. Specs workflow (skill `specs`) at U7.
- Env: `export PATH=$HOME/.dotnet:$PATH`; tests `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1` then grep; GUI: /tmp/claude-1000/gui/start.sh [file], shot.sh; theme via /tmp/claude-1000/sys/settings.json; xdotool needs `windowfocus` for dialogs (no WM); never `pkill -f CamAll.App`.
- Commit trailers: Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com> and Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy

## Condense
- U1..U6 done and committed (U6: Messages panel, toasts, badge, Dialogs.Frame, invalid-file crash fixed); 387 tests pass.

## Drop
- Tool output, file contents, screenshots, logs; details already in plan.md notes.

Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
