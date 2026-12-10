## ADDED Requirements

### Requirement: Swipe a message to reply (CON-155)
Pulling a chat message sideways past a clear point SHALL put a quote of it above the message box, with its author and a
way to remove it; the sent message SHALL keep the quote. A short pull SHALL return the message with no reply, and a
swipe from the screen's back edge SHALL stay Back (CON-154).

#### Scenario: Reply to an answer
- **WHEN** the owner pulls an AI message past the point and sends a message
- **THEN** the sent message shows the quote of that answer
