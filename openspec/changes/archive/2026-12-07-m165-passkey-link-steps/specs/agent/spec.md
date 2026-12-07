## ADDED Requirements

### Requirement: AGT-34 A passkey link a person can follow
`dalan passkey link`, `dalan passkey reset` and `dalan console setup` SHALL print the new link (SITE-31) on its own line
with numbered steps, the Windows Hello hint (set a Windows PIN when that choice is missing) and the command for a new
link. On a desktop (the checks of AGT-16) the agent SHALL open the link in the browser and say so. In a Linux or macOS
terminal the address SHALL be an OSC 8 link.

#### Scenario: Windows desktop
- **GIVEN** a logged-in agent on Windows in a terminal
- **WHEN** the user runs `dalan passkey link`
- **THEN** the link opens in the browser, and the output has the address, the steps and the Windows Hello hint

#### Scenario: Plain text
- **WHEN** the output is redirected, or on Windows
- **THEN** the address is plain, with no escape codes

#### Scenario: No browser
- **WHEN** the user runs `dalan passkey link --no-open`, or the output is redirected
- **THEN** nothing is opened and the steps say to open the link
