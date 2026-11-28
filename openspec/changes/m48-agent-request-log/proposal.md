# m48: the agent prints a line per request

## Why
The owner (2026-11-28) chose that the agent print one line for each request, as the home page demo shows (CLI-106):
the time, the method, the path and the status. Then the person who runs `dalan http` sees each visit as it happens.

## What changes
- AGT-17 (new): for each request it answers, the agent prints `[HH:mm:ss] METHOD /path STATUS` (local time) after the
  answer's head is sent. The query string is left out (it can hold a secret). A request for a site it does not serve
  prints 404; a local app that does not answer prints 502 or 504, as the visitor sees it.
- Only the agent; no server change and no new setting.
