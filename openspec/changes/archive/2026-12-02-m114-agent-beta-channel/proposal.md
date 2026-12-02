# m114: beta versions of the agent (console stage 2, task 2.4)

## Why
Decision 7 of m100, as the owner set it on 2026-12-02: a user turns on "Receive beta versions of the agent" in their own
account; each new release goes only to them; when it works, an admin makes it public and it goes to everyone.

## What changes
- ADM-32 (from m100, changed): Sites keeps who wants beta (`sites.agent_beta`) and which versions are public
  (`sites.agent_public`). The session answer has `channel` (`beta` or `stable`); `update` (SITE-43) goes to a beta user
  for every release, and to a stable user only for a public one. `POST /api/admin/agent-updates/{version}/public`
  makes a version public; the overview rows say which are. The agent reports with its channel (AGT-28).
- Changed from m100: the user turns beta on (no `Agent:BetaUsers` list), and an admin can make a version public at any
  time: the failure rate is on the same row (no `Agent:StableMinReports` gate). A halt (ADM-31) still stops a version.
- CLI-159: the switch in the Access keys section, and "Make public" on the admin overview.
- After this deploy a release reaches only beta users until an admin makes it public.
