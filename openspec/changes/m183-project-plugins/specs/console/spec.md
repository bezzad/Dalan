## MODIFIED Requirements

### Requirement: CON-103 A project turns on OpenSpec and RTK with one button
Each tool of a project (the `project_tools` setting) SHALL be a toggle in its first folder. Turning it on SHALL first
get the tool's latest version, then turn it on there. Turning it off SHALL change only that project: RTK off cuts the
RTK block and the `@RTK.md` line from its CLAUDE.md and removes `RTK.md`; OpenSpec off removes only its Claude skills
and commands and SHALL NOT touch `openspec/`. A tool SHALL show on when the folder has it, and the failure's last
output lines when a command fails.

#### Scenario: Spec-driven project
- **GIVEN** project x whose folder has no OpenSpec skills
- **WHEN** the owner taps OpenSpec on x
- **THEN** `openspec init --tools claude --scope project` runs in its first folder and OpenSpec shows on

#### Scenario: RTK off
- **GIVEN** project x whose CLAUDE.md has the RTK block
- **WHEN** the owner taps RTK on x
- **THEN** the block is cut from CLAUDE.md, the rest of the file stays, and RTK shows off

## ADDED Requirements

### Requirement: CON-115 codebase-memory indexes a project again after work
When codebase-memory is installed and `reindex` is on, after a turn that used a tool able to change files the
console SHALL run `codebase-memory-mcp cli index_repository` on each folder of the turn's project in the background,
`reindex_delay` seconds after the last such turn, one run at a time per project. A project in `reindex_off` (its
codebase-memory toggle) SHALL NOT be indexed.

#### Scenario: A turn edits files
- **GIVEN** codebase-memory is installed and project x is not in `reindex_off`
- **WHEN** a turn in x runs Bash and ends
- **THEN** after `reindex_delay` seconds the console runs `index_repository` with x's folder

#### Scenario: Turned off
- **GIVEN** the owner turned codebase-memory off on x
- **WHEN** a turn in x edits files
- **THEN** nothing is indexed

### Requirement: CON-116 Claude plugins per project
A project tool with a `plugin` id SHALL turn on in the project's first folder with `claude plugin install`, `update`
and `enable`, each `--scope local`: downloaded once for the PC, its latest version on each turn-on. It SHALL turn off
with `claude plugin disable <id> --scope local`, and show on by the folder's `enabledPlugins`. The defaults SHALL
offer frontend-design, playwright, code-review, pr-review-toolkit, feature-dev, security-guidance, code-simplifier
and context7.

#### Scenario: A design plugin on one project
- **GIVEN** frontend-design is off on project x
- **WHEN** the owner taps it
- **THEN** it is installed or updated, enabled only in x's `.claude/settings.local.json`, and shows on

### Requirement: CON-117 Many plugins fit on a phone's project card
The project card SHALL show one folded row "Plugins · N of M on". Opened, it SHALL show the tools as small toggle
chips in two columns, grouped as Design and Code, each green with ✓ when on and grey when off, busy while its job
runs, with the failure's last lines under the grid. The page SHALL NOT scroll sideways at 390 px.

#### Scenario: Ten plugins on a phone
- **GIVEN** a project with eleven tools, three on
- **WHEN** the owner opens Settings → Projects on a phone
- **THEN** the card shows "Plugins · 3 of 11 on", and a tap shows the chips in two columns without a sideways scroll
