# m98: the icon and the title of a home page card on one line

## Why
On the home page, each "What you get" and "Why Dalan" card shows its icon badge on one line and its title under it.
The owner wants the title to sit next to the icon, on the same line (owner, 2026-12-01).

## What changes
- CLI-104: in the "What you get" and "Why Dalan" cards the icon badge and the title share one line (`.card-head`),
  the title in the middle of the badge's height. The plan cards keep their centred look.
- Docs: UI.md.
