## ADDED Requirements

### Requirement: Projects-first navigation with a back stack (CON-154)
On a phone the console SHALL have the bottom navigation Projects, Chat, Terminal and Settings, and Back (button, browser
back or a swipe from the back edge) SHALL go thread → main session → projects and settings page → settings list, never to
the Terminal.

#### Scenario: Back from a thread
- **GIVEN** a thread opened from its main session on a phone
- **WHEN** the owner swipes from the back edge
- **THEN** the main session shows, and a second swipe shows the projects
