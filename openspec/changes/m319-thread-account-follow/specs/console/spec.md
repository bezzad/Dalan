## ADDED Requirements

### Requirement: CON-322 A thread follows its main chat's account only on the same engine
A thread's engine SHALL be the engine its session runs on, or `thread_engine` (CON-121) before it has one. A new thread
SHALL open on its main chat's account of that engine only when the main chat runs the same engine: a Claude thread under a
Claude main chat on its Claude account, a Codex thread under a Codex main chat on its Codex account. Under a main chat of
the other engine it SHALL open on its own engine's default account (Claude's `default_account`, Codex's
`default_codex_account`) and SHALL keep it when the main chat switches. A thread picked by hand SHALL keep its account. One
account MAY serve many threads; nothing SHALL force one account per thread.

#### Scenario: Same engine
- **GIVEN** a main chat on Claude with the account `work`, and `thread_engine` `claude`
- **WHEN** it hands a new task
- **THEN** the thread opens on `work`

#### Scenario: Other engine
- **GIVEN** a main chat on Codex with the Codex account `gm`, the default Claude account `pc`, and `thread_engine` `claude`
- **WHEN** it hands a new task
- **THEN** the thread opens on the Claude account `pc`, not on any account taken from `gm`

#### Scenario: Codex under Codex
- **GIVEN** a main chat on Codex with the Codex account `gm2`, and `thread_engine` `codex`
- **WHEN** it hands a new task
- **THEN** the thread runs Codex on `gm2`

### Requirement: CON-323 A switch of the main chat moves its stopped threads
When the main chat's account of its own engine changes (a Claude account of a Claude chat, a Codex account of a Codex chat;
also a switch that waited for the end of a turn or a carry), each thread of it that runs the same engine and was not picked
by hand SHALL move to the new account and be queued once to continue its task, when its task was paused by a usage limit
(CON-139) or stopped by a limit, a closed chat or a restart. The queue's priority, prerequisites and `thread_max` (CON-143)
rule when it starts, and the resume message says to go on where it stopped. A task the owner or the main session stopped or
cancelled, a question, a done thread and a thread of the other engine SHALL NOT change. When the new account is a Claude
account whose usage reads full (CON-226), a paused thread SHALL stay paused and a stopped one SHALL NOT be sent anything. An
unknown usage (a Codex account) SHALL NOT hold the move. Each moved thread SHALL write one audit event.

#### Scenario: A paused Claude thread
- **GIVEN** a Claude main chat on `rs1` and its Claude thread paused because `rs1` is full
- **WHEN** the owner switches the main chat to `rs2`
- **THEN** the thread goes on once, on `rs2`, with no wait for the resume scheduler

#### Scenario: A stopped thread
- **GIVEN** a thread whose task stopped when the console restarted
- **WHEN** the owner switches the main chat to `rs2`
- **THEN** the thread goes on once, on `rs2`

#### Scenario: Stopped by the owner
- **GIVEN** a thread the owner stopped from the threads list
- **WHEN** the owner switches the main chat to `rs2`
- **THEN** the thread is not sent anything and keeps its account

#### Scenario: A thread of the other engine
- **GIVEN** a Codex main chat and a Claude thread paused by its limit
- **WHEN** the owner switches the main chat's Codex account
- **THEN** the Claude thread does not change

### Requirement: CON-324 The main session hears of a thread's limit, and the card switches it
When a thread's turn ends on a usage limit, the console SHALL at once tell its main session one line, never the limit text:
`[Console thread] The thread "<title>" hit the usage limit of the account <account>` with the reset time when known and what
happens next. It SHALL be told once per pause: a resumed turn that hits the limit again tells nothing more.

The card of a thread that is limited, stopped or failed SHALL have an icon button "Switch account and continue". It SHALL
open a `dialog.modal` with the accounts of the thread's engine as `selection-row` radios (the one it runs on picked), then
Cancel and "Switch and continue" (primary). The pick SHALL move only this thread, kept as its own pick (CON-224), SHALL NOT
change the main chat's account or the default (CON-95, CON-321), SHALL queue its task to continue, end in a toast, and the
main session SHALL be told in one line.

#### Scenario: The main session is told
- **GIVEN** a working thread "Wall" on the account `rs1`
- **WHEN** `rs1` hits its limit, resetting at 14:30
- **THEN** the main session gets one line that "Wall" hit the limit of `rs1`, with 14:30, and no limit text
- **AND** a resumed turn that hits the limit again sends no second line

#### Scenario: Switch account and continue
- **GIVEN** the thread "Wall" limited on `rs1`
- **WHEN** the owner presses "Switch account and continue" on its card and picks `rs2`
- **THEN** the thread goes on on `rs2`, the main chat stays on `rs1`, the default account does not change, and a toast says it

## MODIFIED Requirements

### Requirement: CON-139 A thread stopped by the limit says so
A thread whose turn ends on the usage limit SHALL be in the state `limited` with its reset time: its card says
"Usage limit · resets 14:30". Its main session SHALL NOT be sent the limit text as the thread's reply; it SHALL get only the
one line of CON-324. The thread list in a compact or a carry SHALL say it only stopped. A thread that ends on another error
SHALL tell its main session only a real reply it gave in that turn.

#### Scenario: Thread limit
- **GIVEN** a thread working on an account
- **WHEN** the account hits its limit
- **THEN** its card says "Usage limit · resets 14:30"
- **AND** the main session gets no message with the limit text, only the line of CON-324

### Requirement: CON-224 A thread takes its main chat's account when it starts
A switch of a main chat's account SHALL change no thread at once, wake or send nothing to a finished, cancelled or closed
thread, or one the owner or the main session stopped, and show no toast for a thread; the threads of CON-323 are the one
exception. Just before a thread starts or goes on, it SHALL take its main chat's current account of the same engine
(CON-322), with no compact or carried text; when they match, or the engines differ, nothing SHALL happen. A thread picked by
hand SHALL keep its account. Each move SHALL write one audit event.

#### Scenario: Idle and working threads
- **GIVEN** a main chat on `pc` with a finished thread and a working thread
- **WHEN** the owner switches the main chat to `tok`
- **THEN** no thread is restarted or sent anything, the working thread ends its turn on `pc`, and no thread toast shows

#### Scenario: The next task
- **GIVEN** that switch
- **WHEN** the main session gives the finished thread a new task
- **THEN** the thread goes on on `tok`

#### Scenario: A thread picked by hand
- **GIVEN** a thread the owner switched to `tok2` by hand
- **WHEN** the main chat is switched to `tok` and the thread gets a new task
- **THEN** the thread stays on `tok2`

#### Scenario: A thread paused by the limit
- **GIVEN** a thread paused because `rs1` is full
- **WHEN** the main chat is switched to `rs2`, which has room
- **THEN** the thread goes on once, on `rs2`

#### Scenario: The new account is full
- **GIVEN** a thread paused because `rs1` is full
- **WHEN** the main chat is switched to `rs3`, which is full too
- **THEN** the thread stays paused and nothing is sent to it
