# m57: the start funnel on the admin overview

## Why
The owner (2026-11-28, after an onboarding email from ngrok): see where new users get stuck. The owner chose a funnel
built from what the server already knows about each account, not a record of the pages each person opens: no new
personal data and no change to the privacy page.

## What changes
- ADM-26, ADM-27 (new): `GET /api/admin/funnel?days=N` gives, for the users who joined in the last N days, how many reached
  each step: joined, verified phone (enough to build), made a bot, site or demo, connected (a bot polled or an agent opened),
  a person chatted with their bot. With `step=<name>` it also lists the users who reached that step but not the next.
  Identity, Relay and Sites each answer for their own data through their contracts.
- SITE-28 (new): a site remembers when its agent first connected (`sites.sites.connected_at`).
- CLI-115 (new): under the site statistics, the funnel: a row per step with its count, its share of the joined users
  as a bar, and the drop from the step before; a click lists the users stuck at that step, each a link to their page.
- docs/UI.md: the funnel in "Charts". No new setting: the range is the one of ADM-25 (`StatsMaxDays`), the list size
  `Admin:PageSize`.
