## ADDED Requirements
### Requirement: CON-441 The chat holds its place while an answer runs
The chat (a main session, a general chat and a thread, with Claude and with Codex) SHALL follow the end while the reader is
there. When the reader scrolls up more than 24 px (touch, wheel, trackpad, scrollbar or keys), it SHALL hold: until that
answer ends, no text, thinking or status, tool or thread card, report, image, redraw, or change of the message box or
keyboard SHALL move what the reader sees, unless the content left below is too short to fill the view. An answer is one turn, not one text block or tool step. A smaller movement SHALL not hold,
and the page SHALL not scroll against a finger or wheel in motion. Following SHALL start again when the reader returns to
the end, when the next answer starts, and when the owner's message goes. Opening a card at the end SHALL not scroll away
from it. One helper SHALL do all scrolling of the chat.

#### Scenario: Read the start of a running answer
- **WHEN** the owner scrolls up slowly while text streams, on a phone or a computer
- **THEN** the view stays where they left it through more text, tools, thinking, a thread's report and a taller message box

#### Scenario: A tiny movement
- **WHEN** the view moves a few pixels and stops
- **THEN** new text shows at the end as before

#### Scenario: Back at the end
- **WHEN** the owner scrolls back to the end during the answer
- **THEN** the chat follows new text at once

#### Scenario: The next answer
- **GIVEN** the owner scrolled up and the answer ended
- **WHEN** the next answer starts
- **THEN** the chat goes to the end and follows it

#### Scenario: The transcript is read again
- **WHEN** the page missed events during an answer and draws the chat again
- **THEN** the same message is at the same place on the screen
