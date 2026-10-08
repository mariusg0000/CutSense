# Compaction

## Keep
- Rules: one commit per task; KISS; English code/docs/commits; telegraphic chat; WHAT:/HOW: headers on new files; trailers Co-Authored-By Claude Sonnet 5.5 + Claude-Session (see system reminder).
- Env: `export PATH=$HOME/.dotnet:$PATH`; tests `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1` then grep " error |Passed!|Failed|\[FAIL\]"; never `pkill -f CamAll.App`.
- Next: P3-2 Nesting, read specs/design/cam-nesting.md; then P3-3..P3-9 per plan.md.
- NC File MOP pattern (reuse for new MOP types): MopType enum, MopTypes flag, MopSchema props, MopToolpaths dispatch, PropertyRows EnumProps/CategoryOf, MopHelp, Commands Def "mop.X" + Icons "mop.X" + Shell group + menu.

## Condense
- P3-1 done (433 tests pass), committed.

## Drop
- Tool output, file contents, logs, anything in plan.md/active_task.md/specs.

Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
