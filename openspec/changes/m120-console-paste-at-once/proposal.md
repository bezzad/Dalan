# m120: the terminal pastes at once

## Why
The owner (2026-12-03): pasting in the console terminal is a pain; the paste key opened a box to write in.

## What changes
- CON-32 (new): the paste key types the clipboard at once; the box opens only when the browser refuses (denied or unsupported). The clipboard text is tried first, a picture only when there is no text. An empty clipboard gives a short message.
- No server change, no new setting.
