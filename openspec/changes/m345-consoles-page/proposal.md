# m345: My consoles page follows the design system

## Why
The owner (2026-12-22, from a phone at 360px, English, dark): on My consoles the note "This console is not locked to its computer yet…" had its command beside the sentence, squeezed into a box a few pixels wide, with Copy next to it. The same page also had an empty gap at the top of the card, the same "Tap Add a device…" help under every console, and Online/Offline as plain text.

## What changes
- CLI-195: a note box that holds a command shows the sentence first and the command on its own full-width line under it (`.note-box`, `command()`); the long command scrolls inside its dark box. 
- CLI-196: My consoles uses it. The status is the documented badge, the help line is shown once for the page, the card has no empty top gap, and the rows share both edges.
- `docs/UI.md`: "Note and status boxes" and "List pages" say it; `docs/PAGES.md` is updated.

No new setting.
