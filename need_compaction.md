# Compaction instructions
## Keep
- User: "continua ce ai inceput si apoi stick to the plan"; one commit per task; KISS; English code/docs; telegraphic chat; no migration code.
- Env: `export PATH=$HOME/.dotnet:$PATH`; tests `dotnet test CamAll.slnx > /tmp/claude-1000/all.log 2>&1` then grep.
- Commit trailers: Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>; Claude-Session: https://claude.ai/code/session_01BtuX7NaS8K9eHxiHsieNGy
- Next: P2-4 Gerber/Excellon import, then P2-5 STEP, P2-6 print/calculator, P2-7 specs, then P3.
## Condense
- P2-1 bitmap, P2-2 3D profile extras, P2-3 shaded surfaces (Options View3DWireframe/BackfaceCulling, SurfaceShading) done; 401 tests.
## Drop
- Tool output, file contents, logs.
Summary style: telegraphic; omit anything recoverable from plan.md, active_task.md, or specs/; never shorten Keep items.
