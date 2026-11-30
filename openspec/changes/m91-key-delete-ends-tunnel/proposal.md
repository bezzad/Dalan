# m91: A deleted key ends its tunnel

## Why
Owner (2026-11-30): he deleted all his access keys, but his sites stayed online for hours. A tunnel's WebSocket is
checked only when it opens, and SITE-15 later checks only "suspended" and "builder". So a deleted or expired key, or
an ended login, keeps an open tunnel alive until the next restart. Then the site goes offline with no clear reason.
Deleting a key must stop what the key opened.

## What changes
- SITE-43: a tunnel remembers the access key or login session that opened it. When that key is deleted or expires,
  or that login session ends (logout, "end other sessions"), the WebSocket closes and the site is offline within
  `Sites:AccessCheckSeconds`. New calls with it already fail (AUTH-23).
- No agent change: the agent already stops with "Dalan did not accept your key" when its key is refused.

## Decisions
- Same check and same setting as SITE-15 (`Sites:AccessCheckSeconds`, 60 s): no new setting, no new message.
- Identity answers "is this key or session still valid" through `Dalan.Identity.Contracts`; Sites keeps only the id
  (rule 2).
- Polling tunnels (SITE-06) need nothing: each call is authenticated again.
