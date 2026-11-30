# Tasks

Owner reported 2026-11-30 (screenshot of the browser's confirm box on `/guide/bot`).

- [x] 1. Tests: no `confirm(`, `alert(` or `prompt(` in the client; every `*Confirm` text goes through `ask`; a browser test deletes a key through the box (CLI-143)
- [x] 2. Client: `ask.ts`, the 19 calls, CSS, `goOn`; docs/UI.md
- [x] 3. CI green, final review, merge (PR 222), archive
