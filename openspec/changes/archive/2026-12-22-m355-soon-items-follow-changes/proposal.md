## Why
In "What you get" on the landing page (CLI-37) some items still say "Soon" though they are built: an own domain
(SITE-46 to SITE-52) and preview links (SITE-18 to SITE-20). Nothing moved them when the features shipped. The owner asked
to move the built ones and to tie each other "Soon" item to the OpenSpec change that will build it.

## What Changes
- Own domain and preview links are ready items, in Persian and English.
- A CI test runs a real MCP server (Streamable HTTP) behind the site agent and calls it by the public address (SITE-67).
  The landing item follows its result.
- `soon: true` becomes `soon: "<change folder>"`. A client test fails when that folder is missing or archived, or when
  the two languages differ. The client tests run on every pull request, also one that changes only `openspec/` (DEL-14).
- Each item that stays "Soon" gets its own plan: m356, m357, m358 and m359. No feature is built here.
- A plan has rules but no tests yet, so the rule check skips a change whose proposal has the line `Status: plan only`
  (DEL-02). Once archived, its rules need tests like all others.

## Capabilities
### Modified Capabilities
- `client`: CLI-37
- `sites`: SITE-67
- `delivery`: DEL-02, DEL-14

## Impact
`client/src/pages.ts`, client tests, one Sites test, `scripts/check-rules.sh`, docs. No server or agent code, no new setting.
