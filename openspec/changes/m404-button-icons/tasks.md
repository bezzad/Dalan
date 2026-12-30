Read `design.md` first: sections 3 to 6 are the contract. `test-plan.md` says where each test goes. Part 2 comes first; parts 3, 4 and 5 can then run at the
same time, each in its own worktree. Part 5 can use a fake server until part 3 is merged.

## 1. Before the work
- [ ] 1.1 Check the milestone number and rule IDs again on fresh main; remove `Status: plan only` from the proposal

## 2. Buttons (`src/Relay`, `src/Plugins/Dalan.Telegram`)
- [ ] 2.1 Failing tests for REL-79, REL-17, REL-20, REL-80 (unknown name), TG-31, TG-08, TG-14, and the old JSON byte for byte
- [ ] 2.2 `icon` and `icon_only` in the contracts, the stored keyboards, both doors, the history and the stream; every copy place of `design.md` section 11

## 3. Icons on the server (`src/Relay`, `src/Admin`, `src/Dalan.Host`)
- [ ] 3.1 Failing tests for REL-77, REL-78, REL-80, REL-81, REL-33, SEC-17, SEC-19
- [ ] 3.2 Migration: `relay.button_icons` and `bots.button_icons_version`
- [ ] 3.3 `IconFile`: check a PNG, rewrite an SVG from the allow list (SEC-17)
- [ ] 3.4 `IconConverter`: the socket, places, time and size limits (SEC-19)
- [ ] 3.5 `ButtonIcons` and the builder calls, with lock, audit and bot delete (REL-77, REL-78)
- [ ] 3.6 The list, the picture door and the version in the status (REL-81, REL-33)
- [ ] 3.7 The seven new settings with name, help, range and topic; the socket path hidden

## 4. The converter (`deploy/`, `.github/workflows/pr-checks.yml`)
- [ ] 4.1 Failing tests for SEC-18, OPS-30, OPS-27
- [ ] 4.2 The two units, the package in `setup.sh`, the names and `.socket` in `units.sh` and `pull-deploy.sh`
- [ ] 4.3 `librsvg2-bin` in the CI jobs that need it; the real units tried on the CI machine
- [ ] 4.4 Check the open security fixes of `librsvg2-bin` in the server's Ubuntu version

## 5. Client (`client/`, `ui/`)
- [ ] 5.1 Failing tests for CLI-227 to CLI-231
- [ ] 5.2 List, loading and saved pictures; `sw.js`; logout (CLI-231)
- [ ] 5.3 One button face for both keyboards (CLI-229, CLI-230)
- [ ] 5.4 The card and the form on the bot's page (CLI-227, CLI-228)
- [ ] 5.5 Browser tests at 320px, 740 by 360 and desktop, in both languages and themes, with the alignment; examples in the Development gallery

## 6. Finish
- [ ] 6.1 docs/UI.md (icon on a button, the card, tokens), docs/PAGES.md (bot's page), docs/ARCHITECTURE.md (decisions log: names in messages, the converter), docs/DESIGN.md section 18 (settings), docs/SERVER.md (the units), docs/TESTING.md if CI changes, `llms.txt` (both doors)
- [ ] 6.2 CI and `ui-test` read, reviewed, merged; `server-setup` ended green; the live checks of `test-plan.md` section 5
- [ ] 6.3 Archive this change
