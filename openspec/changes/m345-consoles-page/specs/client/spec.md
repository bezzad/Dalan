## ADDED Requirements

### Requirement: CLI-195 A command goes on its own line under its sentence
A note box that holds a command (docs/UI.md "Note and status boxes") SHALL show the sentence first and the command on its own line under it, as wide as the box (`command()`). A long command SHALL scroll inside its dark box and never share the line with the sentence.

#### Scenario: A phone at 360px
- **GIVEN** a console that is not locked to its computer
- **WHEN** My consoles is open at 320px or 360px, in either language and either theme
- **THEN** the command is under the sentence, as wide as the box, readable, and the page does not scroll sideways

### Requirement: CLI-196 My consoles is one tidy card
My consoles (CLI-181) SHALL show each console's state as the status badge (`.badge.ok` "Online", `.badge.off` "Offline"), the "Add a device" help once for the page and not under every console, rows that share both edges, and no empty gap above the first row. Its lock note (SITE-62) is the box of CLI-195.

#### Scenario: Two consoles
- **WHEN** the user has two consoles
- **THEN** each state is a badge, the "Add a device" help appears once, and the first row follows the help without a gap
