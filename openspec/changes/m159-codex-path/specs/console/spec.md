## ADDED Requirements

### Requirement: CON-81 Codex is found outside the service's PATH
When the `codex` setting and PATH have no Codex, the console SHALL look in the usual install folders: the npm prefix
of `~/.npmrc`, `~/.npm-global/bin`, `~/.local/bin`, nvm and fnm (newest Node first), Volta, Bun, pnpm, Yarn,
Homebrew, `/usr/local/bin` and `/snap/bin`. A file found there SHALL be saved as the `codex` setting and audited
(`codex_found` with its path); when that file is gone, the search SHALL run again. Every Codex process (chat turn,
terminal, sign-in) SHALL get the folder of that file first on its PATH, so `node` of the same install is found.

#### Scenario: Codex installed by npm with its own prefix
- **GIVEN** `codex` is only in `~/.npm-global/bin`, not on the console's PATH
- **WHEN** the owner opens the page
- **THEN** Codex is in the engine list, the path is saved and audited, and a Codex turn runs it with
  `~/.npm-global/bin` first on PATH
