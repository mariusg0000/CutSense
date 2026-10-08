# Compaction
## Keep
- User: "continua ce ai inceput si apoi stick to the plan"; one commit per task; KISS; English code/docs; telegraphic chat; no migration code.
- Env: export PATH=$HOME/.dotnet:$PATH; tests: dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1 then grep " error |Passed!|Failed|\[FAIL\]". GUI: /tmp/claude-1000/gui/start.sh, shot.sh; never pkill -f CamAll.App.
- Commit trailers: Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com> and Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy
- Next: P2-3 shaded surface view (ViewportControl, SurfaceEntity), then P2-4..P2-7, P3.
## Condense
- P2-1 bitmap and P2-2 3D Profile extras (back face, mold, clip) done and committed.
## Drop
- file contents, logs, Profile3DGenerator details.
Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
