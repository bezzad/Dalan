# m195: Dalan Console v2 (plan) and the parent's orchestration engine

## Why
The owner (2026-12-10) approved a full Console v2 design and sent the complete handoff
("DALAN_CONSOLE_V2_BUSINESS_COMPLETE_FOR_CLAUDE.zip": an interactive prototype with mock data, specs 01 to 07 and four
close-ups of the curved thread arrows). It replaces the first package of the same day. Its business core (spec 07):
the parent session of a project is a real orchestrator. It splits work into tasks, gives them a priority and
prerequisites, starts the eligible ones in parallel up to a limit, and can stop, continue, cancel and close its
worker threads. All of it is real console behaviour, never only UI. The prototype is the visual reference; the shipped
console rules (`openspec/specs/console/spec.md`, `docs/CONSOLE*.md`) stay the source of truth for security.

This change holds the audit (`design.md`), the ordered plan (`tasks.md`) and the first step: the orchestration engine
(CON-143 to CON-147). Each later step is its own change and PR.

## The approved design, in short
- Projects first: one **parent session** per project; real work runs in **worker threads**.
- The parent keeps a **task queue**: each task has a thread, a priority, prerequisites and a state. Independent tasks
  run in parallel up to `thread_max`; a task waits for its prerequisites, whatever its priority.
- The parent controls its threads in its answer (markers the console acts on), and the owner can do the same from the
  threads panel: stop, continue, cancel, close, change priority.
- Under each parent message that hands work to a thread, a small clickable **reference card** with the approved
  curved arrow (message → card). Frozen SVG: viewBox 64×40, stroke 1.7, round caps, mirrored in LTR; new thread
  `M58 3 C55 19 27 14 12 33` + `M11 24.6 L12 33 L20.5 32` (brand, bow down); earlier thread
  `M58 35 C54 17 27 24 12 5` + `M50.8 30.4 L58 35 L62.6 27.8` (muted, bow up).
- A thread's header: back to parent, title, one honest state. Phone: bottom nav Projects / Chat / Terminal /
  Settings, in-app back stack, swipe to reply. Desktop: dock, project list, conversation, threads panel. Chat cards
  with Pin and Archive inside. Usage as two concentric rings. Settings: one title, General first.

## Kept as shipped (discrepancies with the package)
- Colours: production tokens (green `--brand`), not the prototype's violet.
- CON-112: no Restore/Unarchive button; an archived session comes back by itself.
- CON-96 / SITE-61: Add a device stays the site's passkey device page.
- Costs: only measured values (CON-73).
- Pause: no engine can suspend a running turn, so there is no Pause. Stop interrupts the turn and keeps the thread and
  its history; Continue runs it again on the same thread.
- Every shipped feature in `design.md`'s table stays.

## New settings (rule 4)
- `thread_max` (3): how many threads may work at once; a queued task waits for a free place.
