# Compaction instructions

## Keep
- Rules: one commit per task; KISS; English code/docs/commits; telegraphic chat; WHAT:/HOW: headers on new files; no migration code; they/them.
- Env: `export PATH=$HOME/.dotnet:$PATH`; tests `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1` then grep `" error |Passed!|Failed|\[FAIL\]"`; never `pkill -f CamAll.App`.
- Commit trailers: `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>` and `Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy`.
- Remaining: P3-4 Rotary post wrapping, P3-5 scripting, P3-6 plugins, P3-7 remappable shortcuts, P3-8 localisation, P3-9 Specify.
- MOP-add pattern: MopType enum, MopTypes flag, MopSchema props, MopToolpaths dispatch, PropertyRows EnumProps/CategoryOf, MopHelp, App Def("mop.X")/Icons/Shell group/menu.

## Condense
- P3-1 NC file (dce1193), P3-2 nesting (4fe14b9), P3-3 lathe (this commit): done, 447 tests pass.

## Drop
- All file contents, tool output, logs.

Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
