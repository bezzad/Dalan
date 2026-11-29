# m62: the header is always on top

## Why
The owner (2026-11-29): on a phone, a tap on a header button (language, theme, bell, user, ☰) over a plan card
opened the card's guide instead. The sticky header and the card's stretched link (CLI-109) both had `z-index: 2`,
and the card comes later in the page, so it won. The same covered open header menus.

## What changes
- CLI-42 (changed): a new scenario. The site header stacks above every part of the page; only the floating layers
  (message menu, toasts, picture viewer) go above it.
- No new settings.
