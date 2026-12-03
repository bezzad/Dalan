## ADDED Requirements

### Requirement: CON-32 Paste at once
The terminal's paste key SHALL type the text on the clipboard into the terminal at once, with no box to write in. A box to paste into SHALL open only when the browser refuses to hand over the clipboard.

#### Scenario: Paste
- **WHEN** the owner presses the paste key and the clipboard holds text
- **THEN** that text is typed into the terminal and no box opens
