## 1. Rules and tests first
- [x] 1.1 Failing client test: ready and soon items, each soon item names an open change (CLI-37)
- [x] 1.2 Failing script test: a plan-only change needs no test, an archived one does (DEL-02)
- [x] 1.3 Workflow test: a pull request that only archives a change runs the client tests (DEL-14)
- [x] 1.4 A real MCP server behind the agent, by the public address (SITE-67)

## 2. Build
- [x] 2.1 Landing items in both languages
- [x] 2.2 `scripts/check-rules.sh` skips plans
- [x] 2.3 Plans m356 to m359
- [x] 2.4 docs/DESIGN.md, docs/UI.md, docs/TESTING.md

## 3. Proof
- [x] 3.1 CI green, diff and `ui-test` reviewed, merged (PR 724), live v1.407.0 checked
- [x] 3.2 A pull request that only archived m357 was red (PR 725, closed)
