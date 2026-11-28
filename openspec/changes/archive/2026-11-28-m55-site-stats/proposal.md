# m55: site statistics on the admin overview

## Why
The owner (2026-11-28): the admin wants to see the site's numbers on the Overview page (screenshot): visits of
dalanet.ir, new users, new demo sites, new bots, daily and all-time, with charts, and which pages people visited.
Rule 7 forbids outside analytics, so Dalan counts by itself, and only counts: no address, cookie or user id is kept.

## What changes
- ADM-23 (new): `POST /api/views` with `{"path"}` adds one view of that page to today's count (`admin.page_views`, one
  row per day and page).
- ADM-24 (new): the first view of the day from an address adds one visitor (`admin.site_days`); the server knows it by
  a keyed hash of the address whose key lives only in memory and is new each day. Nothing about the caller is stored.
- ADM-25 (new): `GET /api/admin/stats?days=30` gives each day of the range (views, visitors, new users, bots, sites,
  demos), the all-time totals, and the most visited pages of the range. Days are counted in `Admin:StatsTimeZone`.
  Identity, Relay and Sites each count their own rows through their contracts.
- CLI-113 (new): the client sends each page it shows, with ids turned into `:id`, and unknown pages as `/404`;
  no cookie goes with it.
- CLI-114 (new): the Overview shows, under its cards, "Site statistics": 7, 30 or 90 days; a card per number (range
  total, today, all time); a bar chart of the chosen card by day (inline SVG, no library); the top pages.
- docs/UI.md: "Charts" part.
- New settings (Admin): `StatsTimeZone` (Asia/Tehran), `StatsMaxDays` (365), `StatsTopPages` (20),
  `PagePathMaxLength` (100), `PagePathsPerDay` (500).
