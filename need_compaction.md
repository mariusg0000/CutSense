# Compaction instructions
## Keep
- User: "continua ce ai inceput si apoi stick to the plan"; one commit per task; KISS; code/docs/commits English; chat telegraphic; no migration code.
- Env: `export PATH=$HOME/.dotnet:$PATH`; tests `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1` then grep " error |Passed!|Failed|\[FAIL\]"; never `pkill -f CamAll.App`.
- Next: P2-2 3D Profile extras (plan.md backlog), then P2-3..P2-7, P3. Known gap: Ctrl+Tab/F1.
- Commit trailers: Co-Authored-By Claude Sonnet 5.5 + Claude-Session url.
## Condense
- UI redesign U1..U7 done. P2-1 Bitmap entity done (395 tests).
## Drop
- File contents, logs, bitmap implementation details (in code/plan.md).
Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
