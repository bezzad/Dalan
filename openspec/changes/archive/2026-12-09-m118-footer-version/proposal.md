# m118: the version is back in the footer

## Why
The owner (2026-12-02) saw `© 2026 Dalan` with no version. Cause: the CI deploy step ran `deploy.sh out <12-char sha>`
with no shown version, on a one-commit checkout, so `version.env` got the sha; the footer (CLI-72) shows only `v1.2.3`.
It started with m93 (OPS-17), when the version became computed; only the server's own pull path computed it.

## What changes
- OPS-28 (new): every deploy path gives the shown version. The CI deploy job fetches the full history and passes
  `deploy/version.sh` as the third argument.
- Tests: a deploy test keeps the CI step wired (OPS-28); a browser test checks the version in the footer (CLI-72) in
  both languages, desktop and phone.
- No new setting.
