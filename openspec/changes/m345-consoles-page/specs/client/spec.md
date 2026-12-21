## ADDED Requirements

### Requirement: CLI-195 A command goes on its own line under its sentence
A note box that holds a command (docs/UI.md "Note and status boxes") SHALL show the sentence first and the command on its own line under it, as wide as the box (`command()`); a long command SHALL scroll inside its dark box and never share the line with the sentence. My consoles (CLI-181) SHALL use it for the lock command, show each console's state as the status badge (`.badge.ok` "Online", `.badge.off` "Offline"), show the "Add a device" help once for the page instead of under every console, keep both edges of its rows the same, and have no empty gap above the first row.

#### Scenario: A phone at 360px
- **GIVEN** a console that is not locked to its computer
- **WHEN** My consoles is open at 320px or 360px, in either language and either theme
- **THEN** the command is under the sentence, as wide as the box, readable, and the page does not scroll sideways

#### Scenario: Two consoles
- **WHEN** the user has two consoles
- **THEN** each state is a badge, and the "Add a device" help appears once
