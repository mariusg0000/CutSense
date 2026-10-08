# Compaction instructions

## Keep
- Rules: one commit per task, KISS, English code/docs, telegraphic chat, no migration code, WHAT:/HOW: headers in new files, they/them pronouns.
- Commit trailers: Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com> and Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy
- Env: export PATH=$HOME/.dotnet:$PATH; tests: dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1, grep " error |Passed!|Failed|\[FAIL\]". Never pkill -f CamAll.App.
- Next: P2-7 (specs: Implemented docs for P2, Design marks, decision records, specs.md index, project-context; STEP Resolution is in drawing units, spec says mm), then P3 (lathe, scripting, plugins, nesting, NC back-plot, rotary, localisation, shortcuts).

## Condense
- P2-1..P2-6 done and committed (423 tests); details and gaps in plan.md.

## Drop
- Tool output, file contents, logs.

Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
