## ADDED Requirements

### Requirement: CLI-143 Changelog
`/changelog` SHALL be a public page, for a visitor and for a logged-in user, and the Resources column of every public page's footer SHALL link it. The client build SHALL write `changelog.json` from the code history of main, first parent only, with no person or AI writing it: one entry per commit, newest first, with the version the server shows for that commit (OPS-17: `v<VERSION>.<commits since VERSION changed>`, `v0.0.<n>` before any VERSION), the commit time, the title and its pull request number. The page SHALL show each entry as `<version> / <yyyy-MM-dd HH:mm in Tehran>` and the title under it, left to right with Latin digits in both languages. A title with one of the words fix, fixes, fixed, fixing, bug, bugs, broken, no longer, crash, crashes, revert, reverts, hotfix or regression SHALL get a "Fix" tag. `changelog.json` SHALL NOT be part of the service worker's hash (CLI-124). Without a code history the list SHALL be empty and the page SHALL say so.

#### Scenario: A release
- **GIVEN** VERSION is `1.1` and main has 212 commits after it changed
- **WHEN** the newest commit is built
- **THEN** the first entry is `v1.1.212 / 2026-11-30 19:26` with its title, the same version as `/health`

#### Scenario: A fix
- **WHEN** a commit's title is "Fix bot icon editor: picture blocked by the CSP (#198)"
- **THEN** its entry shows the title with `(#198)` and a "Fix" tag

#### Scenario: Footer link
- **WHEN** a public page is drawn, in Persian or in English
- **THEN** the Resources column of its footer links `/changelog`

#### Scenario: A server-only release
- **GIVEN** a commit that changes only server code
- **WHEN** it is built
- **THEN** `changelog.json` has a new entry, but the service worker's hash does not change and no open app reloads
