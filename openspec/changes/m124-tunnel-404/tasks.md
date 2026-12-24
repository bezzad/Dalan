# Tasks

- [x] 1. Spec: CLI-40 changed, CLI-173 and SITE-57 added
- [x] 2. Client: `tunnel.ts`, `notFoundSection`, the chat uses it for `bot_not_found`; tests (PR 294, 296, 335)
- [x] 3. Server: `SitePages` embeds the approved WebP for `site_not_found` and `demo_not_found`; test (PR 294, 335)
- [x] 4. Verify the four language/theme combinations and narrow screens, run pr-checks, review ui-test evidence. (PR 335: `not-found.spec.ts` at 320 px, Result green)
- [ ] 5. After the next deploy open `/@nobody` and `nobody.dalans.ir`, then archive this change

## Open, 2026-12-25
- `https://<unknown>.dalans.ir` shows the tunnel on the live server (404, the approved picture).
- `/no-such-page` opened directly on the live site is an empty 404: the server has no page for it (`ClientApp.MapClientPage`,
  CLI-01), so the scenario of CLI-40 works only for an address the client itself opens. The browser test does not see it,
  because its test server answers every path with the page. Fix it or change the rule before the archive.
- `/@nobody` asks a visitor to log in first; with a login it is checked by the browser test only, not on the live site.
