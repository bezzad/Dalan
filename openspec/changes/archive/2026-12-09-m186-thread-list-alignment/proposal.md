# m186: threads live inside their session, and alignment is a rule

## Why
Owner (2026-12-09): the console's home and session list show threads as if they were sessions, but a thread lives
inside its main session (like the Claude app). A session with threads needs one button that opens their list. The
owner also had to ask for alignment again and again: rows, icon buttons and headers do not line up. Alignment becomes a
rule of the design system with a browser test, so it is never asked for again.

## What changes
- CON-125 (changed): a thread is no longer marked with 🧵 in the session list; it is not in the list at all.
- CON-126: the home and the Sessions tab list sessions only. A session with threads gets a Threads icon button (with the
  number of threads) just before its Archive button; it opens a sheet with that session's threads and their state, and
  a tap opens one. A main session shows on the home's active list while it or one of its threads is active or waiting.
  Inside a session the header's threads button (CON-124) stays at the header's end.
- CON-127 and CLI-184: Alignment. docs/UI.md gets an "Alignment" section: rows of a list share both edges, icon buttons
  of one group have one size and one centre line, gaps come from the spacing tokens, RTL is the mirror of LTR. A browser
  test measures the console (header, sessions list, home list, thread sheet) and the site (header tools, list rows) in
  both languages and fails CI on a misalignment.
- No new setting.
