## ADDED Requirements

### Requirement: CLI-143 Dalan asks in its own box
The client SHALL never use the browser's own `confirm()`, `alert()` or `prompt()` boxes. Every question before a step with no way back, and every message a bot sends with `show_alert`, SHALL show in Dalan's own modal box in the page's language and theme (docs/UI.md). A question SHALL have Cancel and a button with the step's own word (for example "Delete" or "New token"), red when the step removes something. Cancel SHALL have the focus. Cancel, Esc, a press outside the box and a new screen SHALL answer no, and nothing SHALL be sent.

#### Scenario: New token
- **WHEN** the builder presses "New token" on the bot guide
- **THEN** Dalan's own box asks "With a new token the old one stops at once. Go on?" with Cancel and "New token"
- **AND** the browser's "dalanet.ir says" box never shows

#### Scenario: Cancel sends nothing
- **GIVEN** the box asks before a key is deleted
- **WHEN** the user presses Cancel, presses Esc or presses outside the box
- **THEN** the box closes and the key stays

#### Scenario: A bot's alert
- **WHEN** a bot answers a button press with `show_alert` and a text
- **THEN** the text shows in Dalan's own box with Close
