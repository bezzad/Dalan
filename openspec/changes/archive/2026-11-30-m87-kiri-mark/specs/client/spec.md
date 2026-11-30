## MODIFIED Requirements

### Requirement: CLI-135 Icons to pick the system
Wherever a command changes by system (landing install line, `/guide/site` step 1, `/guide/bot` token step), one shared picker SHALL show (owner, 2026-11-29, after ngrok): round icon-only buttons with each system's mark, drawn by the client (rule 7), the name in tooltip and `aria-label`, the chosen one filled; a system with no mark under "…". Kiri SHALL have its own mark, its leaning face with two eyes (owner, 2026-11-30), so the landing page and `/guide/site` show no "…". The visitor's system SHALL be chosen first. The command SHALL be in one round pill with `$` (`>` for PowerShell) and Copy.

#### Scenario: The visitor's system first
- **WHEN** a visitor on Windows opens the landing page
- **THEN** Windows is chosen and the pill shows `> irm <site>/install.ps1 | iex`; on macOS, Linux or an iPhone it is `$ curl -fsSL <site>/install.sh | sh`

#### Scenario: Icons with names
- **WHEN** the picker is drawn
- **THEN** each system is a round button with only its mark, and its name is its tooltip and its accessible name

#### Scenario: Kiri has its mark
- **WHEN** a builder presses the Kiri mark in step 1 of `/guide/site`
- **THEN** Kiri is chosen, no "…" is shown, and the pill shows `kiri build -t dalan <site>/agent.Dockerfile`
