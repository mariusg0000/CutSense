# Compaction instructions
## Keep
- Rules: one commit per task, KISS, English code/docs/commits, telegraphic chat, no migration code, WHAT:/HOW: headers on new files, they/them.
- Env: `export PATH=$HOME/.dotnet:$PATH`; tests `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1` then grep " error |Passed!|Failed|\[FAIL\]"; never `pkill -f CamAll.App`.
- Commit trailers: Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com> and Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy
- Next: P2-5 STEP import, P2-6 printing/calculator, P2-7 Specify, then P3 (see plan.md).
## Condense
- P2-1..P2-4 done and committed; 408 tests pass.
## Drop
- Tool output, file contents, Gerber parser details (in GerberFiles.cs header).
Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
