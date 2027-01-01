Read `design.md` first: section 3 is the contract. Parts 1 and 2 may run at the same time, each in its own worktree, and may be merged in any order. Part 3 starts when both are live.
Write the failing test of a rule first and tag it with its ID. Keep the line `Status: plan only` in the proposal until task 4.1, because the rules are built in three merges.

## 1. Server (`src/Relay`, `src/Plugins/Dalan.Telegram`, `src/Admin`, `src/Dalan.Host`)
- [ ] 1.1 Check the milestone number and rule IDs on fresh main
- [ ] 1.2 Failing tests in `tests/Dalan.Relay.Tests`: REL-79, REL-82 to REL-85 (send, form, edit, delete, clear, quote, merge, press, old JSON byte for byte, a row of an older release, NUL and half a surrogate pair)
- [ ] 1.3 `Icons` in the contracts and the stored content, the one function of design section 4, both doors of the core API (JSON and form), the history and the stream; model snapshot with no SQL
- [ ] 1.4 The errors of design 3.4 with field and limit; a form field over its size is a 400, not a 500
- [ ] 1.5 Failing tests in `tests/Dalan.Telegram.Tests`, then `reply_markup.icons` in and out: TG-31, TG-32, with the real `Telegram.Bot`
- [ ] 1.6 Failing tests, then the page size with `more` (REL-86) and the compression of this one answer (REL-87)
- [ ] 1.7 The three settings in `appsettings.json`, `RelayOptions`, `settings.json` (names of design section 5, help, range) and `topics.ts`; the count in `adminSettings.spec.ts`; docs/DESIGN.md section 18
- [ ] 1.8 PR, green checks, whole diff read, merge; the old uploaded icons still show on the live site

## 2. Client (`client/`, `ui/`, one line in `src/Dalan.Host/SecurityHeaders.cs`)
- [ ] 2.1 First test: an SVG with `<style>` shows as a `data:` picture under the real CSP in Chromium and WebKit (SEC-04); then `img-src 'self' data:`
- [ ] 2.2 Test files: one unchanged icon of each set of CLI-232 with its licence, the editor files of m404, and the bad files of SEC-20 and SEC-21
- [ ] 2.3 Failing tests, then the new module for design 6.2: SEC-20, SEC-21, CLI-232, CLI-233, CLI-236
- [ ] 2.4 Failing tests, then `buttonFace.ts`, `messages.ts` and `chat.ts`: the message's own `icons` first, then the old list; CLI-229, CLI-230, CLI-234; redraw without losing the focus
- [ ] 2.5 Kept drawings with their limit, cleared at logout and at the end of a session (CLI-235)
- [ ] 2.6 `more` in open, older pages and sync (CLI-06)
- [ ] 2.7 Development gallery: `currentColor`, logo, no colour, broken, alone; docs/UI.md "Chat keyboard icons"
- [ ] 2.8 Browser tests at 320px, 740 by 360 and desktop, in both languages and themes, with forced colours and the alignment lines
- [ ] 2.9 PR, green checks and `ui-test` read, whole diff read, merge; the old uploaded icons still show on the live site

## 3. Removal (after parts 1 and 2 are live)
- [ ] 3.1 Tell the main session which live bots still send names (only names and counts, no message text), and that they will show text
- [ ] 3.2 Tests of the removal with the old IDs (REL-77, REL-78, REL-80, REL-81, CLI-227, CLI-228, CLI-231, SEC-17 to SEC-19, OPS-30) and of REL-33; delete the other tests of the old way
- [ ] 3.3 Server: everything in design section 8; the table and the column stay, the migration changes only the model, a bot's delete still deletes its rows
- [ ] 3.4 Client: the card, its texts, the old list, the mask style, the special path in `sw.js`; the new worker deletes `dalan-button-icons` (CLI-235)
- [ ] 3.5 `deploy/`: units deleted, `setup.sh`, `units.sh`, `install.sh`, their tests, `icon_unit_test.sh`, `librsvg2-bin` in `pr-checks.yml` and `scripts/ci.sh` (OPS-31)
- [ ] 3.6 `/llms.txt`: both parts about named icons replaced by design 3.3, the `icons` field, the limits, `currentColor`, and why an icon may not show (the browser's console says it); the access key text no longer names button icons
- [ ] 3.7 A test runs the Python and the curl example of `/llms.txt` as written, with only the address changed, against a test server (REL-88)
- [ ] 3.8 docs/UI.md, docs/PAGES.md, docs/SERVER.md, docs/TESTING.md, docs/DESIGN.md section 18, docs/ARCHITECTURE.md (decision: the icon is in the message)
- [ ] 3.9 PR, green checks and `ui-test` read, whole diff read, merge; `server-setup` ended green

## 4. Final check
- [ ] 4.1 Remove `Status: plan only`; `scripts/check-rules.sh` finds a test for every rule of this change
- [ ] 4.2 On the live site, read only: the version, the CSP header, `/button-icons/1/x.png` is 404, `/llms.txt` has the new examples, the admin settings show the three new keys and none of the old
- [ ] 4.3 On the server, read only: no `dalan-icon` unit, no `librsvg2-bin`, Dalan ready; the old table still has its rows
- [ ] 4.4 **Final acceptance (REL-88)**: download an icon from lucide.dev, put it in an empty folder, run the example with a test bot, and see it on the button in light and dark, on a phone and a computer. No other step. With no test bot at hand, the owner does this with their own bot
- [ ] 4.5 Archive this change
