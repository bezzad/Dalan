## MODIFIED Requirements

### Requirement: OPS-17 A version that counts up
A release of main (OPS-16) SHALL have `Dalan__Version=v<main>.<major>.<revision>` and `Dalan__Commit=<12 characters of the sha>` in `version.env`; `/health` (private, OPS-06) SHALL give both, and the release folder SHALL keep the sha as its name. Counted on the first-parent history of main: `<main>` is the first number in `VERSION` (the owner raises it), a commit that changes only docs (`openspec/`, `docs/`, `*.md`) SHALL add 1 to `<revision>`, and any other commit SHALL add 1 to `<major>` and set `<revision>` to 0.

#### Scenario: A new VERSION
- **GIVEN** the commit of main that sets `VERSION` to a new main, `1`
- **WHEN** the server builds and deploys it
- **THEN** the version is `v1.0.0`, and the release folder is named by the sha

#### Scenario: Every update counts up
- **GIVEN** the server runs `v1.87.2`
- **WHEN** the next commit of main changes code (a feature, a fix, a script or a test)
- **THEN** the version is `v1.88.0`

#### Scenario: A docs update
- **GIVEN** the server runs `v1.88.0`
- **WHEN** the next commit of main changes only `openspec/`, `docs/` or `*.md` files
- **THEN** the version is `v1.88.1`

#### Scenario: Same main
- **WHEN** a commit changes `VERSION` from `1.1` to `1`
- **THEN** main stays `1` and the commit counts as a code update

#### Scenario: Before any VERSION
- **WHEN** a commit older than any `VERSION` is counted
- **THEN** its main is `0`

#### Scenario: Local run
- **WHEN** Dalan runs with no `version.env`
- **THEN** `/health` gives `version` `dev` and `commit` ""
