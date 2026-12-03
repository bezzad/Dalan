# m124: the tunnel 404

## Why
The owner (2026-12-03): `/@mofid` with no such bot showed an empty chat with a red line at the bottom. A name that
is not found should show a real 404 page with a picture of Dalan: a tunnel of arches with ۴۰۴ at its end.

## What changes
- CLI-40: the not-found page draws the tunnel (the closed gate is gone).
- CLI-173 (new): a bot name that is not found shows the same page, not an empty chat.
- SITE-57 (new): the Dalan pages for an unknown site or demo show the same picture.
- The picture is drawn in code (no image file, no foreign host, rule 7). No new setting.
