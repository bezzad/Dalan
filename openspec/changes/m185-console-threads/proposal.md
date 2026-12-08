# m185: threads, a header account for the page, and a model picker

## Why
Owner (2026-12-09): a side question in the middle of a session derails it. Like Claude desktop's Projects, the main
session of a project should only talk and coordinate (the orchestrator), and the real work should run in threads
(workers). The owner also wants the header's account to follow the page (the m168 rule "the header is the default
for new sessions only" is replaced), a model picker in the chat's second bar, and two parts in Settings: the main
session and the threads, each with engine, model, effort and permissions. All of it ships in one milestone, since
the threads need the other parts.

## What changes
- CON-32, CON-75 (changed), CON-119: the header's account button follows the page. On the sessions list, settings
  or the new-session home it is the app's default; inside a chat or a thread it is that chat's own account, and a
  pick there switches only that chat.
- CON-68 (changed), CON-120: the second bar shows the chat's model (`Opus 5.5`) in place of the account chip. A pick
  changes only this chat (or the new one being drafted) and applies from its next message (`--model`).
- CON-121: ⚙︎ Settings → Chat has two parts, "Main session" and "Threads", each with engine, model, effort and
  permissions. The main part stays on this device as before; the threads part is kept on the PC (the console starts
  threads by itself). New settings: `threads` (on), `thread_engine` (claude), `thread_model` (default),
  `thread_effort` (default), `thread_mode` (acceptEdits).
- CON-122: with `threads` on, a Claude chat that is not a thread is told it is the orchestrator: it talks and plans,
  and hands each real task to a thread with `[[console:thread]] {"title": "...", "task": "..."}` on its own line. The
  console starts the thread as a new session in the same folder and project, on the chat's account and the thread
  defaults; a task with the title of an existing thread of the same chat goes to that thread.
- CON-123: the main chat shows a card per thread (icon, title, its state: working, waiting for a permission, has a
  question, done). A tap opens the thread; inside a thread a "Main session" button goes back. When a thread ends a
  turn, the main session is told (done, or its question) in a console message.
- CON-124: the header has a threads button while a chat with threads is open; it lists the chat's threads with
  their state.
- CON-125: a thread is a worker: it is told its task and that it ends its reply with `[[console:question]]` when it
  needs the owner. The session list marks threads with 🧵.
