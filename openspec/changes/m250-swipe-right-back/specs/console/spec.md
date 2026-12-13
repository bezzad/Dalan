## ADDED Requirements

### Requirement: CON-205 Swipe right on an empty place to go back on a phone
On a phone (the console's narrow layout, below the desktop workspace), a swipe to the right in both languages that starts
on an empty place SHALL do what Back does (CON-154): a thread goes to its main session, a chat to the list it was opened
from, a settings page to the settings list. The swipe SHALL be mostly sideways, long and quick enough, and SHALL NOT start
on a message, the message box, a button, link or field, a part that scrolls sideways (a table, a code block), the terminal,
or while text is selected, nor at the screen's left edge (the browser's own back). While the finger moves the page MAY
follow it, but not with reduced motion. A computer SHALL have no such swipe.

#### Scenario: From a thread to the projects
- **GIVEN** a thread opened from its project's main session on a phone
- **WHEN** the owner swipes right twice on an empty place of the chat
- **THEN** the main session shows, then the projects

#### Scenario: Not on a message
- **WHEN** the owner swipes right on a message, the message box or a code block, or with text selected
- **THEN** the chat stays

#### Scenario: A computer
- **WHEN** the screen is a desktop workspace
- **THEN** a right swipe changes nothing
