## MODIFIED Requirements

### Requirement: CON-125 A thread is a worker
A thread SHALL be told in its first message that it is a thread of the main session, its task, and that it ends its
reply with `[[console:question]]` on its own last line when it needs the owner's answer. The console SHALL take the
marker out and set the thread's state to "has a question". A thread SHALL get no orchestrator rule. A thread SHALL NOT
be listed as a session; it is reached from its main session (CON-123, CON-124, CON-126).

#### Scenario: A question
- **WHEN** a thread's reply ends with `[[console:question]]`
- **THEN** the reply is shown without it, the thread's state is "has a question", and the main session is told its question

## ADDED Requirements

### Requirement: CON-126 Threads inside their session
The home and the Sessions tab SHALL list sessions only. A session with threads SHALL have a Threads icon button with
their number, sized like Archive and just before it, that opens a sheet of its threads with their state; a tap opens
one. The home SHALL list a main session while it or a thread of it is active or waiting.

#### Scenario: A session with two threads
- **GIVEN** a main session with two threads, one working
- **WHEN** the Sessions tab is shown
- **THEN** only the main session has a card, with a Threads button showing 2 just before Archive
- **AND** the button opens a sheet with both threads, and a tap on one opens it

#### Scenario: Home
- **GIVEN** an idle main session whose thread is working
- **WHEN** the home is shown
- **THEN** the main session is in the active list with its Threads button, and the thread has no card

### Requirement: CON-127 Alignment in the console
The console SHALL follow docs/UI.md "Alignment": rows of one list share both edges; icon buttons of one group (a
card's actions, a header, a list head) have one size and one centre line and equal gaps; a row's actions sit at the
same distance from the row's end; RTL is the mirror of LTR. A browser test SHALL measure the header, the sessions list,
the home list and the thread sheet in both languages and fail on a misalignment over 1 px.

#### Scenario: A misaligned button
- **GIVEN** a header icon button 2 px lower than the others
- **WHEN** the alignment test runs
- **THEN** it fails and names the button
