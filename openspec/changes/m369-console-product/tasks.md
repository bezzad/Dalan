Thread 1 prepared this change. Threads 2 to 5 build it in this order, each in its own PR. The rules stay `Status: plan only` until
thread 5: each thread still writes the failing test first, tagged with the rule ID. Read `design.md` before writing any text.

## 1. Base (thread 1)
- [x] 1.1 Capability table and the real way in (`design.md`)
- [x] 1.2 Product pictures, their CI job and the test of the files (CLI-198)

## 2. Product page `/console` (thread 2)
Paths: `client`, `src/Dalan.Host/ClientApp.cs`, `src/Admin/Dalan.Admin/PublicPages`, `tests`, `docs`.
- [x] 2.1 Failing tests for CLI-199, CLI-200, CLI-203, CLI-204, ADM-15, ADM-35 and the header (CLI-42)
- [x] 2.2 The page and its texts in both languages; the address in `ClientApp.cs`, `client/src/pages.ts` (`pageFor`) and the page list of `tests/client-e2e/server.mjs`
- [x] 2.3 The fourth header link and the footer's Product column; the header fits at 760px in both languages
- [x] 2.4 Title, description, canonical address and picture of each public page (CLI-203)
- [x] 2.5 `/sitemap.xml`, `/robots.txt` (ADM-35), in the host (`PageHeads.cs`) beside the heads they share
- [x] 2.7 The console part of `/llms.txt` (ADM-15) and its test: `src/Admin/Dalan.Admin/PublicPages/llms.txt`
- [x] 2.6 `docs/UI.md` ("Header links", "Product pictures", "Scroll story"), the gallery, `docs/PAGES.md`; a visual case `console-product` in `ui-baseline.spec.ts` and `visual-scope.mjs`

## 3. Home page and showcase (thread 3)
Paths: `client`, `tests/client-e2e`, `docs`.
- [x] 3.1 Failing tests for CLI-26, CLI-104, CLI-109, CLI-126, CLI-136, CLI-201, CLI-202, CLI-205
- [x] 3.2 Hero, the third product card, the console part, the closing call and the page's descriptions
- [x] 3.3 The part "From Dalan" of the showcase, with the preview a visitor can operate (CLI-205)
- [x] 3.4 `docs/UI.md` ("Landing page", "A colour per card", "Console preview"), the gallery, `docs/DESIGN.md` (three products)

## 4. The guide `/guide/console` (thread 4)
Paths: `client`, `tests/client-e2e`, `docs`.
- [x] 4.1 Failing tests for CLI-162 and CLI-180
- [x] 4.2 The journey of `design.md` section 2, with the shared flow parts (`flow.ts`, `osPicker.ts`) and the pictures
- [x] 4.3 The third card on `/guide`; `docs/PAGES.md`, `docs/CONSOLE.md` section 1 if a step changed

## 5. Final review and archive (thread 5)
- [ ] 5.1 Check each sentence of the pages against `design.md` section 1 and the code of that day (the terminal is on from the start, CON-19: `/console` still says that the person turns it on); no "VPN", no country name in English, nothing about what Dalan does not offer
- [ ] 5.2 Both languages, both themes, phone 320 and 390px, 740 × 360, desktop; keyboard, screen reader names, reduced motion, nothing from another host
- [ ] 5.3 Make the pictures again if the console's look changed since they were made
- [ ] 5.4 Remove `Status: plan only` from the proposal; `scripts/check-rules.sh` is green
- [ ] 5.5 Check the live site after the deploy: `/console`, `/sitemap.xml`, `/robots.txt`, `/llms.txt`, the page source of `/console`
- [ ] 5.6 Check the milestone number and rule IDs again on fresh main, archive the change
