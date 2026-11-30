# m85: a public changelog

## Why
The owner (2026-11-30) wants to see what every release changed, from the site, without asking an AI to read the code.
Many sessions merge to main every day, so the list must be made by the build, not written by hand.

## What changes
- CLI-143 (new): a public page `/changelog`, linked in the footer under Resources. The client build makes
  `changelog.json` from the code history of main (first parent): one entry per release, newest first, as
  `<version> / <date time in Tehran>` and the title. The version is the one the server shows (OPS-17). A title with a
  fix word gets a "Fix" tag.
- `changelog.json` is left out of the service worker's hash, so a release that changes only the server still reloads
  nobody (CLI-124).
- CI checks out the whole history in the build job, so a release built by CI has the full list.
- No new setting.
