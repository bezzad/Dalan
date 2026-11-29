# m72: Icons to pick the system, like ngrok

## Why
The owner (2026-11-29) wants every place where the command changes by system to look clean, like ngrok's: a row of round
icon buttons, not text tabs ("Linux / macOS | Windows") or a list of devices.

## What changes
- CLI-135 (new): one shared system picker (`osPicker`) and command pill (`commandPill`): round icon-only buttons with
  the system's mark (Linux, Raspberry Pi, Windows, macOS, Docker), the name in the tooltip and `aria-label`, the chosen
  one filled, Kiri under "…". The visitor's system is chosen first.
- Used on the landing install line (CLI-26), step 1 of `/guide/site` and the token step of `/guide/bot` (CLI-111).
- The marks are drawn in the client (rule 7): Apple, Tux, Raspberry Pi and Docker from Simple Icons (CC0), Windows by hand.
- docs/UI.md: the system picker and the command pill. No new settings.
