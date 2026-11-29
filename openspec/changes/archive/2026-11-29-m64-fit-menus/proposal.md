# m64: menus fit a phone screen

## Why
The owner (2026-11-29, screenshot of `/bots` in Persian on a phone): the Documentation menu opens past the left edge
of the screen, most in right-to-left. Menu lines must be short and every menu must open inside the screen.

## What changes
- CLI-125 (new): every drop-down menu (`details.menu`: Documentation, the bell, the user menu) SHALL open inside the
  screen with an 8px margin, in both directions; when it would cross an edge it moves back in, and it is never wider
  than the screen less 16px. Menu lines are short: the Documentation menu says "Bot guide", "Site guide",
  "Login with Dalan" and "For AI (llms.txt)", not the long page titles.
- No new settings.
