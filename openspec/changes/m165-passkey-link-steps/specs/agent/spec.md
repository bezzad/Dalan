## ADDED Requirements

### Requirement: AGT-34 A passkey link a person can follow
`dalan passkey link`, `dalan passkey reset` and `dalan console setup` SHALL print a new one-time link (SITE-31) on its own
line with numbered steps: open the link (on this computer or a phone), press "Make the passkey", and on Windows pick
"Windows Hello", with how to set a Windows PIN when that choice is missing; and the command for a new link. On a
desktop (the checks of AGT-16: a terminal, not `--no-open`, on Linux a desktop and not systemd) the agent SHALL open the
link in the default browser and say so. In a terminal of Linux or macOS whose `TERM` is set and not `dumb`, the address
SHALL be an OSC 8 link; on Windows and in redirected output it SHALL be the plain address. A failure to open SHALL never
stop the command.

#### Scenario: Windows desktop
- **GIVEN** a logged-in agent on Windows in a terminal
- **WHEN** the user runs `dalan passkey link`
- **THEN** the link opens in the browser, and the output has the address, the steps and the Windows Hello hint

#### Scenario: No browser
- **WHEN** the user runs `dalan passkey link --no-open`, or the output is redirected
- **THEN** nothing is opened and the steps say to open the link
