# m124: the tunnel 404

## Why
The owner (2026-12-03): `/@mofid` with no such bot showed an empty chat with a red line at the bottom. A name that
is not found should show a real 404 page with a picture of Dalan: a tunnel of arches with 404 at its end.

## What changes
- CLI-40: the not-found page uses the approved WebP (the closed gate is gone).
- CLI-173 (new): a bot name that is not found shows the same page, not an empty chat.
- SITE-57 (new): the Dalan pages for an unknown site or demo show the same picture.
- One approved local WebP, embedded into the standalone site pages and served by the client. No foreign host (rule 7) and no new setting.
