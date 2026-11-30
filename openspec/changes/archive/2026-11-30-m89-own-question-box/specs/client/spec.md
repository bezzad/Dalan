## ADDED Requirements

### Requirement: CLI-143 Dalan asks in its own box
The client SHALL never use the browser's `confirm()`, `alert()` or `prompt()`. Every question before a step with no way back, and a bot's `show_alert` text, SHALL show in Dalan's own modal box (docs/UI.md). A question SHALL have Cancel, with the focus, and the step's own word, red when it removes something.

#### Scenario: New token
- **WHEN** the builder presses "New token" on a bot's own page (`/bots/<username>`)
- **THEN** Dalan's own box asks "With a new token the old one stops at once. Go on?" with Cancel and "New token"
- **AND** the browser's "dalanet.ir says" box never shows

#### Scenario: Cancel sends nothing
- **GIVEN** the box asks before a key is deleted
- **WHEN** the user presses Cancel, presses Esc or presses outside the box
- **THEN** the box closes and the key stays

#### Scenario: A bot's alert
- **WHEN** a bot answers a button press with `show_alert` and a text
- **THEN** the text shows in Dalan's own box with Close
