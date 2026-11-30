# m87: Kiri gets its own mark

## Why
Owner (2026-11-30): on the landing page and in `/guide/site` the "…" button of the system picker hides only one
system, Kiri. A button for one hidden item is an extra click for nothing.

## What changes
- CLI-135: Kiri has its own mark (its leaning face with two eyes, after the icon on runkiri.com), drawn by the client
  (rule 7). With every system marked, "…" is not shown; it stays for a future system with no mark.

## Decisions
- One colour like the other marks (`currentColor`), not Kiri's yellow, so the row looks the same in both themes.
