## ADDED Requirements

### Requirement: The thread beside its main session on a desktop (CON-153)
On a screen 1100px wide or more, opening a thread from its main session SHALL show the thread in a second pane beside
the main session, both live; Close SHALL leave the main session alone. A narrower screen SHALL keep one pane with Back.

#### Scenario: Desktop
- **GIVEN** a 1440px screen with a main session open
- **WHEN** the owner opens one of its threads
- **THEN** the thread shows beside the main session and both can be written to
