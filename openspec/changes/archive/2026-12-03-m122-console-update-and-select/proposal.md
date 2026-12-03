# m122: console shows the new version after an update, and sessions can be selected on a phone

## Why
The owner (2026-12-03): after updating, the console showed none of the new features, and tapping a session card always
opened the session, so many could not be selected.
Cause 1: `dalan update` (and `install.sh`) only put the new file on disk; the running service kept the old version, so
the page never saw a new build. Cause 2: the only way to select was a small checkbox; a tap anywhere else opened the session.

## What changes
- AGT-31 (new): `dalan service restart`; `dalan update` and `install.sh` restart the installed service, so the new version runs now.
- CON-38 (new): the console tells the open page when a new version is running: a banner with a Reload button when the page
  cannot reload by itself (a draft is typed); static files are never served from the browser's cache.
- CON-39 (new): select mode on the Sessions page: a Select button, long-press on a card, a big checkbox as its own tap
  target; in select mode a tap on a card ticks it and never opens it.
- No new setting.
