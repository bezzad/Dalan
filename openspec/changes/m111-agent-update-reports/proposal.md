# m111: update reports, the failure rate and the automatic halt (console stage 2, tasks 2.2b and 2.3)

## Why
Decision 7 of m100: a bad release must stop by itself before it reaches every agent, and the admin must see how updates go.
m110 updates and rolls back; this milestone reports each try and acts on the reports.

## What changes
- AGT-28 (from m100): after each update try the agent posts `{agent_version, from_version, os, arch, channel, result}` to
  `POST /api/agent/reports` with its key. `failure` (bad signature or file) is posted by the downloading agent; the
  launcher leaves `success`, `rollback` and `blocked` in `versions/report`, and the next `dalan run` posts it when its
  tunnel opens. `channel` is `stable` until ADM-32 (task 2.4).
- AGT-27 (from m100): a downloaded file that is gone at the switch keeps the old version, reports `blocked`, and
  `dalan status` warns until a later update works. The server puts a notice in the owner's inbox (NTF-12) on a `blocked`
  report; the alert door with a revoke link stays NTF-15 (task 2.5).
- ADM-30 (from m100): Sites saves the six fields (no user, no PC name, no path; the access log keeps the address as
  always, rule 13). The admin overview shows per version and channel: tries, successes, the failure rate, and halted.
- ADM-31 (from m100): when a version has at least `Sites:AgentHaltMinReports` reports and its failure rate is over
  `Sites:AgentHaltFailurePercent`, the server stops offering it (no `update`, SITE-43) and puts a notice in each admin's
  inbox. An admin can start it again.
- New settings: `Sites:AgentHaltMinReports` (20), `Sites:AgentHaltFailurePercent` (5); m100 named them `Agent:...`.
