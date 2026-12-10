## ADDED Requirements

### Requirement: The parent's task checklist in the threads panel (CON-150)
The threads panel of a main session SHALL show its tasks as one checklist card, in the queue's order: a done task
struck through with a tick, a running one with a turning ring (still with reduced motion), a queued one with a dotted
circle, a blocked one with a lock and the title it waits for, each with its priority. Over five rows it SHALL fold,
with Show more and Show less. Each row SHALL offer the owner's controls that fit its state (CON-145).

#### Scenario: Three tasks
- **GIVEN** a main session with a done task, a running task and a task blocked by the running one
- **WHEN** the owner opens the threads panel
- **THEN** the checklist shows the three rows in that order with their marks, and the blocked one names its prerequisite

### Requirement: The folded checklist above the message box (CON-151)
While a main session has tasks that are not done, the chat SHALL show above its message box one folded line of the
checklist (the running task, and "N more") and an "N threads" chip; a tap on either SHALL open the threads panel.

#### Scenario: Work in progress
- **GIVEN** a main session with two running tasks and one queued
- **THEN** above the message box the folded checklist and a "3 threads" chip show, and a tap opens the panel
