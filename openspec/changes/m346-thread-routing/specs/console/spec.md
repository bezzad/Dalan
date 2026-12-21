## ADDED Requirements

### Requirement: CON-400 A hand carries a task spec
A hand MAY carry a task spec including id, deliverables, preferred capabilities, preferred_model, preferred_effort, workload (small, medium, large), a required engine and `category` (`edit`, `bug`, `feature`, `frontend`, `backend`, `architecture`, `tests`,
`docs`, `copy`, `image`, `review`, `research`), `needs` (required capabilities: `code`, `reasoning`, `frontend`,
`image`, `docs`, `persian`, `tests`), `complexity`, `risk` (`low`, `medium`, `high`), `scope` (`small`, `medium`,
`large`), `accept` (acceptance criteria), `tdd` (true or false), `touches` (path prefixes the task changes) and `why`
(a short reason). The console SHALL check each field; a bad hard constraint, size, path or edge SHALL refuse the hand, other bad values SHALL be dropped and named once in the console's
answer, never asked again in a loop. A hand with no `category`, `complexity` or `risk` SHALL run on the fixed policy
`route_missing` (`standard`: the standard tier, medium effort), and the main session SHALL be told it had no spec. The
spec SHALL be kept with the task and old tasks without one SHALL keep working.

#### Scenario: A hand with no spec
- **WHEN** the main session hands `{"title": "Fix", "task": "…"}`
- **THEN** the task is queued on the standard tier with medium effort, and the console's message says it had no spec

#### Scenario: A bad field
- **WHEN** a hand has `"complexity": "huge"`
- **THEN** the hand is refused, and the message names the bad field once

### Requirement: CON-401 No silent inheritance of the main chat's setup
A new thread SHALL run the model and effort the router picked (CON-403), or the model and effort its hand names; it
SHALL never take the main chat's model or effort because the hand named none. Its account SHALL be chosen when it
starts (CON-404).

#### Scenario: The main chat runs a strong model
- **GIVEN** the main chat runs `opus` on max effort
- **WHEN** it hands a task with `"category": "edit", "complexity": "low"`
- **THEN** the thread starts on a cheap-tier model with low effort, not on `opus` max

### Requirement: CON-402 The model catalog
The router SHALL know only models that are on (CON-297) on an engine that is on and installed: Claude's own names, the
custom ones, the local ones and Codex's own list for its signed-in accounts. Each model SHALL have its engine, its
efforts (Codex: its own levels; a free or local model: none), a tier (`cheap`, `standard`, `strong`) from
`model_tiers` (name pattern → tier) and capabilities from `model_caps` (name pattern → list). Only the built-in coding families SHALL default to
`code`, `reasoning`, `frontend`, `docs` and `tests`; any other capability (such as `image` or `persian`) SHALL come only
from `model_caps`. The defaults SHALL rate only names whose own list says what they are (`*opus*`, `*astra*` strong;
`*sonnet*`, `*sol*`, `*terra*` standard; `*haiku*`, `*luna*` cheap). A model with no tier SHALL be used only when a
hand or a rule names it.

#### Scenario: No model makes pictures
- **GIVEN** `model_caps` gives no model `image`
- **WHEN** a hand has `"category": "image"`
- **THEN** it is refused with the reason that no model that is on has the capability `image`

### Requirement: CON-403 Routing by capability and size
The router SHALL pick an ordered list of fitting models and an effort for each task, by deterministic code: the larger
of `complexity` and `risk` sets the lowest tier (low cheap, medium standard, high strong; a `large` scope one step more)
and the effort (low, medium, high; high complexity with high risk `xhigh`). The owner's rules (`project_route_rules` of
the task's project first, then `route_rules`), each `{category, engine?, tier?, model?, need?, mode}`, SHALL apply:
`required` keeps only fitting models, `preferred` orders them first. The cheapest tier that is enough SHALL come first.
A model below the lowest tier SHALL never be picked, also when accounts are short. The effort SHALL be one the model
supports (the nearest higher one, else its highest). Every pick SHALL have a short reason. A hand that names `model`
or `effort` SHALL be kept (checked as CON-375) and a required capability it lacks SHALL refuse it. With `route_auto`
off a hand with no model SHALL take the standard tier.

#### Scenario: A small edit
- **WHEN** a hand has `"category": "edit", "complexity": "low", "risk": "low"`
- **THEN** the thread runs a cheap model with low effort

#### Scenario: A complex architecture task
- **WHEN** a hand has `"category": "architecture", "complexity": "high", "risk": "high"`
- **THEN** the thread runs a strong model with xhigh effort and the reason says why

#### Scenario: Preferred against required
- **GIVEN** the rule `{"category": "copy", "engine": "codex", "mode": "preferred"}` and Codex has no room
- **WHEN** a hand has `"category": "copy"`
- **THEN** the task runs on a fitting Claude model
- **AND** with `"mode": "required"` it waits for Codex instead

### Requirement: CON-404 One resource manager for every project
Before a task starts, the console SHALL read each account's room from the numbers it keeps (never a network read under
its lock): the lower of the 5-hour and 7-day room. Numbers older than `quota_fresh` seconds, stale, failed or with a
passed reset SHALL be unknown, never room. Each account SHALL be in a band: full (no room), low (under `quota_low`),
mid (up to `quota_high`), high (above it) or unknown; a band SHALL move up only `quota_hysteresis` points past its
line. The account SHALL be chosen when the task starts, under the queue's one lock, for all projects together: the
hand's or the owner's pinned account (CON-224) when it has room, else the main chat's account when it has room, else
the account with the most known room. A running task SHALL count against its account until it ends, so two starts
never take the same place.

#### Scenario: Two tasks, one place
- **GIVEN** one account in the mid band and two queued tasks from two projects
- **WHEN** the queue moves
- **THEN** exactly one task starts on it and the other waits

#### Scenario: Old numbers
- **GIVEN** an account with no known exhaustion whose numbers are older than `quota_fresh`
- **THEN** it is unknown: at most `quota_unknown_slots` tasks run on it and it never counts as having room

### Requirement: CON-405 The number of threads follows the room
The places for threads SHALL be the lower of `thread_max` (one when threads run one after another) and: `slots_many`
(4) with three or more accounts in the mid or high band, `slots_two` (2) with two, `slots_one_high` (2) with one high,
1 with one mid or only low accounts, `quota_unknown_slots` per unknown account when no account is known, and 0 when
every account is full. A task on a free or local model SHALL not need an account's room. A lower number SHALL only
hold new starts back: a running task is never stopped for it.

#### Scenario: Three full, one at 20 percent
- **GIVEN** four accounts, three full and one with 20 percent room
- **WHEN** four tasks are queued
- **THEN** one task runs and the others wait

#### Scenario: Three healthy accounts
- **GIVEN** three accounts with more than 50 percent room and `thread_max` 4
- **THEN** four tasks run at once

### Requirement: CON-406 Completion first
The console SHALL start queued tasks in this order: priority (a task queued longer than `queue_aging` seconds counts one
priority higher, per period), then a task that goes on (resume), then a task more tasks wait for, then age. When the
only room is in the low band, a task that goes on SHALL take precedence over new work. When no fitting account has room, the task SHALL
stay queued with the reason and the earliest reset, and start by itself when a reset gives room.

#### Scenario: Finish first
- **GIVEN** one account in the low band, a stopped task queued to go on and a new task of higher age
- **THEN** only the task that goes on starts

### Requirement: CON-407 A strict task graph
A task SHALL start only when every prerequisite is done. A prerequisite that failed or was cancelled, or that is not
in the store, SHALL block the task, show it blocked with the reason, and tell the main session once, with the line that
frees it. `[[console:control]] {"title", "action": "unblock"}` SHALL drop the failed, cancelled and unknown
prerequisites of the thread's waiting task. A prerequisite that is continued SHALL make the task wait again. A cycle or
an unknown title SHALL still be refused when handed (CON-144).

#### Scenario: A cancelled prerequisite
- **GIVEN** `B` waits for `A`
- **WHEN** `A` is cancelled
- **THEN** `B` does not start, shows blocked by `A`, and the main session is told once
- **AND** after `unblock` on `B` it starts

#### Scenario: A failed prerequisite goes on
- **GIVEN** `B` is blocked because `A` failed
- **WHEN** `A` is continued
- **THEN** `B` waits for `A` again and starts after `A` is done

### Requirement: CON-408 No parallel edits of the same files
Two tasks in the same folder whose `touches` overlap (one path is a prefix of the other) SHALL never run at the same
time; the later one SHALL wait with the reason. Each thread SHALL be told to work in its own git worktree and branch
from the fresh main branch, never to switch branches in the shared folder, and to rebase before it merges.

#### Scenario: Same file
- **GIVEN** `A` touches `src/app.cs` and works
- **WHEN** `B` with `touches: ["src/"]` is ready in the same folder
- **THEN** `B` waits until `A` ends

### Requirement: CON-409 Test-first tasks
A hand with `"tdd": true` SHALL tell its thread the test-first steps: write the test, run it, report
`[[console:tdd]] {"phase": "red", "kind": "assertion", "evidence": "…"}` when it fails for the missing behaviour, write
the code, report `{"phase": "green"}`. A red of kind `build` (or any other kind) SHALL not count, and the thread SHALL be
told so. Such a task SHALL be done only after a valid red and then green; else the thread is told, at most twice, then
it waits for the main session.

#### Scenario: A build error is not red
- **WHEN** a TDD thread reports `{"phase": "red", "kind": "build"}`
- **THEN** the task records no valid red and the thread is told to make the test fail on the missing behaviour

### Requirement: CON-410 Failover on a limit
When a thread's turn stops on a usage limit, the console SHALL move it, when nothing pins its account, to an account of
its engine with room (it goes on in the same session), else, when nothing pins its model and its needs allow, to the
first fitting model of the other engine with room, with a handoff brief (task, acceptance, checklist done and open,
last summary, and to check the repository before it repeats a step); else it SHALL wait for the reset (CON-226). The
thread keeps its id, history and audit; a session id is never reused across engines.

#### Scenario: Claude full, Codex free
- **GIVEN** a thread on Claude with no pin hits the limit, every Claude account is full and a Codex account has room
- **THEN** the thread goes on, on a fitting Codex model, with the handoff brief, and the main session is told

#### Scenario: Pinned
- **GIVEN** the hand named the account
- **THEN** the thread waits for the reset

### Requirement: CON-411 Escalation
`[[console:control]] {"title", "action": "escalate"}` SHALL move a thread one step up from its next turn: a higher effort,
else the next tier. The console SHALL escalate by itself, once per step, when a task ends unfinished after the checklist
nudges with no new done step, or fails twice for a reason that is not the infrastructure (the worker could not start,
the session could not open, its chat closed, a restart, a limit). Never more than `route_escalate_max` steps per task.

#### Scenario: No progress
- **GIVEN** a thread on a standard model at medium effort
- **WHEN** its turn ends with open checklist steps after two nudges and no step was done
- **THEN** its next turn runs at high effort and the main session is told

### Requirement: CON-412 Routing history
Each task that ends (done, failed or cancelled) SHALL add to `route_stats` its category, complexity, tier, effort, run
time and outcome, kept in the sealed store when its session or thread is archived. An estimate SHALL use a bucket only
after `route_min_samples` runs. The usage report SHALL show the buckets with enough runs. Percentages of a subscription
SHALL never be shown as money or tokens.

#### Scenario: History in the report
- **GIVEN** five done `bug` tasks of medium complexity on the standard tier
- **WHEN** the main session asks `[[console:usage]]`
- **THEN** the report shows that bucket with its runs, done share and median time

### Requirement: CON-415 The orchestrator plans with a task spec
The main session's rule SHALL ask for the task spec of CON-400 with each hand, say that the console picks the model,
effort and account, how many threads run and when, and give an example of one request split by skill (contract and
tests first, then backend and frontend, then Persian copy) with `after`.

#### Scenario: The rule
- **WHEN** a project's main session starts
- **THEN** its prompt names `category`, `complexity`, `needs`, `after`, `tdd` and `[[console:tdd]]`

### Requirement: CON-413 Inspect a decision
The thread checklist SHALL disclose the effective setup, specialization, route reason, dependency and quota waits, retry time if known, escalation, transfer and TDD state in both languages.

#### Scenario: Mobile
- **WHEN** a waiting thread is inspected on a phone
- **THEN** details wrap inside the dialog and the session list remains compact

### Requirement: CON-414 Edit routing
Settings SHALL expose automatic routing, global and project preferences and requirements, model ratings, quota bands and concurrency settings. Existing manual controls SHALL remain available. The API SHALL reject invalid policy before saving it.

#### Scenario: Invalid thresholds
- **WHEN** low is greater than high
- **THEN** the policy stays unchanged

### Requirement: CON-416 Temporary planning
The console SHALL classify project planning turns by size and risk, using an eligible model and effort on the same engine for automatic planning without replacing the saved parent choice. Explicit parent picks stay in force.

#### Scenario: A high risk architecture request
- **WHEN** a project main session on automatic selection plans a critical scheduler change
- **THEN** it uses the strong tier when available for this turn and keeps the saved selection

## MODIFIED Requirements

### Requirement: CON-354 Threads inherit effort once
A new thread SHALL take the router's effort at creation unless its hand names one (CON-375). A thread SHALL keep
later changes independently of the main chat.

#### Scenario: A thread chooses its own effort
- **WHEN** a main chat on High creates a medium task and the owner changes the thread to Low
- **THEN** the thread starts on Medium, reopens on Low and the main chat stays on High

### Requirement: CON-325 A thread follows its main chat's account only on the same engine
A new thread SHALL prefer its main chat's account of the thread's engine only when the main chat runs the same
engine (Claude under Claude, Codex under Codex). Under a main chat of the other engine it SHALL prefer its own engine's
default account and SHALL keep it when the main chat switches. A thread picked by hand SHALL keep its account. One account
MAY serve many threads.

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

### Requirement: CON-224 A thread takes its main chat's account when it starts
A switch of a main chat's account SHALL change no thread at once, wake or send nothing to a finished, cancelled, closed
or stopped thread, and show no toast for a thread; CON-326 is the one exception. Just before a thread starts or goes on, it
SHALL prefer its main chat's eligible account of the same engine (CON-325), with no compact or carried text. A thread picked
by hand SHALL keep its account. Each move SHALL write one audit event.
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

### Requirement: CON-121 Defaults for the main session and for threads
⚙︎ Settings → Models SHALL have two parts, Parent defaults (the permissions of new sessions) and Child threads (the
`threads` switch, engine and permissions: `thread_engine`, `thread_mode`). There SHALL be no default model or effort for
sessions or threads: the owner picks a session's model in its chat, and a thread's model and effort come from the task router (CON-375). Both parts SHALL be kept on the PC (CON-142). A chat or thread changes its own model from its bar
(CON-120).

#### Scenario: Sonnet talks, Opus works
- **GIVEN** the owner picks `claude-sonnet-5-5` in the main chat
- **WHEN** it hands a task with `"model": "claude-opus-5-5"`
- **THEN** the session runs with `--model claude-sonnet-5-5` and the thread with `--model claude-opus-5-5`

#### Scenario: The thread takes the main chat's model
- **GIVEN** the owner picks `claude-sonnet-5-5` in a project's main chat
- **WHEN** it hands a task to a thread without a model and without a task spec
- **THEN** the thread does not take `claude-sonnet-5-5` by itself: the router applies the `route_missing` policy (CON-401)

### Requirement: CON-143 The parent's task queue
Each task the main session hands (`[[console:thread]]` with `priority` and `after`) SHALL be kept in the sealed
store as a task of its thread with a priority (`high`, `normal`, `low`). A thread SHALL run one task at a time. The
console SHALL start eligible tasks in the order of CON-406 while fewer threads work than the places of CON-405 (one
waiting for the owner's answer or a usage limit holds no place), at every change, never only when a page is open.

#### Scenario: Urgent first, one place
- **GIVEN** `thread_max` is 1
- **WHEN** the main session hands `A` (normal) and then `C` (high) in one answer
- **THEN** `C` starts and `A` stays queued until `C` ends

#### Scenario: Two in parallel
- **GIVEN** `thread_max` is 2 and the accounts have room for two
- **WHEN** the main session hands `A` and `C`
- **THEN** both threads work at once

### Requirement: CON-144 A task waits for its prerequisites
A task with `after` SHALL stay blocked until the latest task of each named thread is done, whatever its priority
(CON-407). A failed, cancelled, stopped or unknown prerequisite SHALL keep it blocked. A hand that makes a cycle, or names
an unknown thread, SHALL be refused and the main session told why.

#### Scenario: B after A
- **GIVEN** `B` was handed with `after: ["A"]` and a high priority
- **WHEN** `A` still works
- **THEN** `B` is blocked, and it starts only after `A` is done

#### Scenario: A cycle
- **WHEN** a hand would make `A` wait for `B` and `B` wait for `A`
- **THEN** nothing new is queued and the main session gets a console message about the cycle

### Requirement: CON-375 The main session picks a thread's account, model and effort
A hand MAY name `account`, `model` and `effort`; the model decides the engine (CON-291). With no model the router picks
it (CON-401, CON-403); with no effort, the router's effort for that model; with no account, the resource manager's
(CON-404). A named account SHALL count as picked by hand. An account not added for that engine, a model that is off or
an unknown effort SHALL be refused with the reason.

#### Scenario: Photo work on its own model
- **WHEN** the main session hands `{"title": "Photos", "task": "...", "model": "claude-sonnet-5-5", "effort": "low", "account": "astra"}`
- **THEN** the thread starts with `--model claude-sonnet-5-5`, effort low, on the account `astra`

#### Scenario: Refused
- **WHEN** a hand names the account `nope` or a model that is off
- **THEN** no task is queued and the main session is told the reason

### Requirement: CON-377 The main session reads accounts, usage and models
A line `[[console:usage]]` in a project main session's answer SHALL be taken out, and the console's next message SHALL
list each Claude and Codex account (name, label, default or not, 5-hour and 7-day use with reset, or why unknown, and
its band), the models that are on with their tier and capabilities, the efforts of each engine and Codex model, the
routing rules, the places for threads now, the history of CON-412 and `thread_limit_warn`, from the numbers the console
keeps (CON-319). It SHALL never hold a token, key or path.

#### Scenario: Ask
- **WHEN** the main session answers `Checking.` and `[[console:usage]]`
- **THEN** the chat shows `Checking.` and the next console message lists the accounts with their usage and band, the
  models with their tiers and the efforts

## REMOVED Requirements

### Requirement: CON-337 A cancelled prerequisite frees its tasks
**Reason**: the owner wants a task that needs its prerequisite's result never to start without it (CON-407).
**Migration**: a task that waited for a cancelled task is blocked; the main session frees it with `unblock` or cancels it.
