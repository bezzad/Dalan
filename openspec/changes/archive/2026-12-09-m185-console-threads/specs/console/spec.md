## MODIFIED Requirements

### Requirement: CON-32 One session, one account
Each chat SHALL run on its own Claude account, shown in the app header while the chat is open (CON-119) as a button
that lists the accounts. Picking another SHALL switch only that session: it resumes on the new account (CON-27), after
the current answer when one runs; the app's default account SHALL NOT change. The app's default account (the header
outside a chat, and ⚙︎ Settings) SHALL be used only by sessions made after it changes; no open session SHALL move. A
session SHALL reopen on the account it last ran on.

#### Scenario: Only this session
- **GIVEN** two open chats on the account `pc`
- **WHEN** the page switches the first one to `work`
- **THEN** the first resumes its session with `work`'s token and the second still runs on `pc`
- **AND** the default account is still `pc`

#### Scenario: Default account
- **GIVEN** an open chat on `pc`
- **WHEN** the owner makes `work` the default account
- **THEN** the open chat stays on `pc`, and a new session starts on `work`

#### Scenario: Reopen
- **GIVEN** a session switched to `work` and closed
- **WHEN** the page reopens it
- **THEN** it runs on `work`

### Requirement: CON-75 One account menu for the app and for a chat
The console SHALL have one account menu, opened from the header (CON-119): for the app's default (new sessions only)
outside a chat, and for that chat only inside one. A pick in one SHALL NOT change the other. Its rows SHALL be the
Claude accounts with their usage, then the local models that are on. "This PC" SHALL be listed only while it is in
use. The menu SHALL fit the screen.

#### Scenario: A chat goes on with a local model
- **GIVEN** a Claude session and a local model that is on
- **WHEN** the owner opens the account menu in the chat and taps the local model
- **THEN** the chat goes on with that model, and the header button shows the model's name
- **AND** a later tap on a Claude account brings the chat back to Claude on that account
- **AND** on the sessions list the header shows the app's default, and new sessions still start on it

#### Scenario: The app's default from the header
- **GIVEN** no chat is open
- **WHEN** the owner opens the header's menu and picks a local model
- **THEN** the same rows are shown as in a chat's menu, with Token history under them
- **AND** new sessions start with that model, and an open session keeps its own model

#### Scenario: This PC is not listed
- **GIVEN** the accounts This PC and Work, and Work is in use
- **WHEN** the owner opens the menu
- **THEN** Work is listed and This PC is not

#### Scenario: A local model as the choice
- **WHEN** a local model is the choice of the app or of a chat
- **THEN** its button shows the model's name in place of the usage ring

#### Scenario: A Codex chat
- **WHEN** the owner opens the menu of a Codex chat
- **THEN** it lists the Codex accounts (CON-64)

### Requirement: CON-68 Session header and composer alignment
The console SHALL show the same app header, including its version and Settings button, on every view. Inside a chat the
session bar SHALL have two rows: a state dot without words (the state in its tooltip and for screen readers) and the
title; then the chat's model (CON-120) and its project, and End, Archive and New session as icon buttons with
tooltips. There SHALL be no Session details panel. The model panel SHALL appear below the bar in the page flow.

#### Scenario: Narrow active chat
- **WHEN** a session is displayed on a narrow phone in Persian or English
- **THEN** its title and model can shorten to fit, and the composer actions align with the message field
- **AND** opening the model panel leaves the bar, chat and composer available without horizontal scrolling

#### Scenario: Session details and settings
- **WHEN** the owner points at End, Archive or New session
- **THEN** each shows its name as a tooltip and has it as its accessible label, with no visible text
- **AND** the app Settings button stays in the app header

## ADDED Requirements

### Requirement: CON-119 The header account follows the page
The header's account button SHALL show the account of the page: the app's default on the sessions list, Settings and
the new-session home; inside a chat or a thread, that chat's own account (its usage ring, or its Codex account or
local model). A pick SHALL change only what the button shows.

#### Scenario: In a chat
- **GIVEN** the default account is `work` and an open chat runs on `pc`
- **WHEN** the owner looks at the header in the chat
- **THEN** it shows `pc`, and a pick of `work` there switches only that chat
- **AND** on the sessions list the header shows `work`

### Requirement: CON-120 A model picker in the chat bar
The chat's second bar SHALL show the model of the chat (or thread, or the new one being drafted) as a button with a
short name (`claude-opus-5-5` as `Opus 5.5`). It SHALL open a menu of the models that are on for the chat's engine. A
pick SHALL change only that chat and SHALL apply from its next message, after the answer running now; the app's
defaults SHALL NOT change.

#### Scenario: A stronger model for one chat
- **GIVEN** an open Claude chat on the default model
- **WHEN** the owner picks `claude-opus-5-5` in the bar
- **THEN** the bar shows `Opus 5.5` and the chat's next message runs with `--model claude-opus-5-5`
- **AND** a new session still starts on the default model

### Requirement: CON-121 Defaults for the main session and for threads
⚙︎ Settings → Chat SHALL have two parts, Main session and Threads, each with engine, model, effort and permissions.
The main part SHALL be the default of the sessions the owner starts (kept on the device); the threads part SHALL be
kept on the PC (`thread_engine`, `thread_model`, `thread_effort`, `thread_mode`, and the `threads` switch, on) and be
the setup of every new thread. A chat or thread changes its own model from its bar (CON-120).

#### Scenario: Sonnet talks, Opus works
- **GIVEN** the main part's model is `claude-sonnet-5-5` and the threads part's is `claude-opus-5-5`
- **WHEN** the owner starts a session and it hands a task to a thread
- **THEN** the session runs with `--model claude-sonnet-5-5` and the thread with `--model claude-opus-5-5`

### Requirement: CON-122 The main session hands tasks to threads
With `threads` on, a Claude chat that is not a thread SHALL be told it is the orchestrator: it talks, and hands each
real task to a thread by a line `[[console:thread]] {"title": "...", "task": "..."}`. The console SHALL take the line
out and start a new session in the chat's folder, on its account and the thread defaults, the task its first message.
A task with the title of a thread of the same chat SHALL go to that thread.

#### Scenario: A new thread
- **GIVEN** threads are on and an open chat in project `work`
- **WHEN** its answer has `[[console:thread]] {"title": "Fix login", "task": "fix the login page"}`
- **THEN** the reply is shown without the line, and a new session starts in the same folder with the task
- **AND** the thread is listed under the chat with the title `Fix login`

#### Scenario: The same thread
- **GIVEN** the chat has the thread `Fix login`
- **WHEN** a later answer hands a task titled `Fix login`
- **THEN** the task goes to that thread and no new session starts

#### Scenario: Off
- **GIVEN** `threads` is off
- **THEN** the system prompt has no orchestrator rule and the marker starts nothing

### Requirement: CON-123 Thread cards and the main session told
The main chat SHALL show a card for each of its threads: its icon, title and state (working, waiting for a
permission, has a question, done), updated live. A tap SHALL open the thread as a chat; inside a thread a "Main
session" button SHALL go back to the main chat. When a thread ends a turn, the main session SHALL be told in a console
message (CON-94) that the thread is done, or its question, with the thread's last reply in short.

#### Scenario: Done
- **GIVEN** a thread started by the chat
- **WHEN** the thread's turn ends
- **THEN** its card says done, and the chat gets a console message with the thread's title and its last reply

#### Scenario: Back
- **WHEN** the owner taps the card and then "Main session"
- **THEN** the thread opens as a chat, then the main chat opens again

### Requirement: CON-124 The threads list
While a chat that has threads (or a thread) is open, the header SHALL show a threads button with the number of threads
still working. It SHALL open a list of the main chat's threads with their state; a tap opens one.
`GET /api/threads?sid=` SHALL return them: id, title, task, state, last reply in short.

#### Scenario: Two threads
- **GIVEN** a chat with a working thread and a done thread
- **WHEN** the owner taps the threads button
- **THEN** both are listed with their states, and the button shows 1

### Requirement: CON-125 A thread is a worker
A thread SHALL be told in its first message that it is a thread of the main session, its task, and that it ends its
reply with `[[console:question]]` on its own last line when it needs the owner's answer. The console SHALL take the
marker out and set the thread's state to "has a question". A thread SHALL get no orchestrator rule, and SHALL be marked
with 🧵 in the session list.

#### Scenario: A question
- **WHEN** a thread's reply ends with `[[console:question]]`
- **THEN** the reply is shown without it, the thread's state is "has a question", and the main session is told its question
