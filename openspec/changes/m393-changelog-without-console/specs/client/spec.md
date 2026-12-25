## MODIFIED Requirements

### Requirement: CLI-145 Changelog
`/changelog` SHALL be a public page, linked in the Resources column of every public page's footer. The client build SHALL write `changelog.json` from the first-parent history of main, with no person or AI writing it: one entry per main or major release (revision 0, OPS-17), newest first, with its version, the time, the title and the pull request. A docs-only commit SHALL have no entry. A console release SHALL have no entry either, and it SHALL still count in the version numbers: a commit that changes the console's code (`agent/Dalan.Agent/Console/`, `agent/Dalan.Console/`, `tests/console/`, `tests/Dalan.Console.Tests/`; not their `.md` files) and nothing else but tests and docs, or a pull request on the fixed list of older console releases (`client/changelog-console.ts`). A fix SHALL get a "Fix" tag. The file SHALL NOT be part of the service worker's hash (CLI-124).

#### Scenario: A release
- **GIVEN** VERSION holds main `1` and main has 88 code commits since main 1 began
- **WHEN** the newest commit is built
- **THEN** the first entry is `v1.88.0 / 2026-11-30 19:26` with its title, the same version as `/health`

#### Scenario: A docs-only commit
- **GIVEN** the release `v1.88.0`
- **WHEN** a commit that changes only `openspec/` is built (`v1.88.1`)
- **THEN** the changelog has no entry for it, and the first entry is still `v1.88.0`

#### Scenario: Before any VERSION
- **WHEN** the 7th code commit of main, older than VERSION, is listed
- **THEN** its version is `v0.7.0`

#### Scenario: How an entry looks
- **WHEN** the page shows an entry, in Persian or in English
- **THEN** it reads `<version> / <yyyy-MM-dd HH:mm in Tehran>` with the title under it, left to right, Latin digits

#### Scenario: A fix
- **WHEN** a commit's title is "Fix bot icon editor: picture blocked by the CSP (#198)"
- **THEN** its entry shows the title with `(#198)` and a "Fix" tag
- **AND** only these words in a title make a fix: fix, fixes, fixed, fixing, bug, bugs, broken, no longer, crash, crashes, revert, reverts, hotfix, regression

#### Scenario: A title names Iran
- **WHEN** a commit's title is "Milestone 11: Iran server setup"
- **THEN** its entry says "Milestone 11: the country server setup" (CLI-41)

#### Scenario: An old merge commit
- **WHEN** a commit's title is "Merge pull request #9 from <user>/<branch>" and its body starts with "Record real client addresses"
- **THEN** its entry shows "Record real client addresses" with `(#9)`, never the branch

#### Scenario: Private names
- **WHEN** a title names the owner's account or the AI helper ("bezzad", "Claude", "Claude Code", "CLAUDE.md")
- **THEN** the entry says "the owner", "AI", "the AI tool" or "project rules" instead

#### Scenario: No code history
- **GIVEN** a copy of the code without its history
- **WHEN** it is built
- **THEN** the list is empty and the page says so

#### Scenario: Footer link
- **WHEN** a public page is drawn, in Persian or in English
- **THEN** the Resources column of its footer links `/changelog`

#### Scenario: A server-only release
- **GIVEN** a commit that changes only server code
- **WHEN** it is built
- **THEN** `changelog.json` has a new entry, but the service worker's hash does not change and no open app reloads

#### Scenario: A console release
- **GIVEN** the release `v1.88.0`
- **WHEN** the next commit changes only `agent/Dalan.Agent/Console/` and its tests (`v1.89.0`), and the one after it changes the site (`v1.90.0`)
- **THEN** the changelog lists `v1.90.0` and `v1.88.0`, not `v1.89.0`

#### Scenario: The console and something else
- **WHEN** a commit changes the console and also the site, the Bot API or the agent outside the console
- **THEN** it has its entry
