# m111: a site's requests on its own page; the guide shows the last 10

## Why
Step 5 of the site guide ("See the visits", CLI-111) shows every request the server keeps (up to 50), so it gets crowded
(owner, 2026-12-02). The owner asked for a separate place per site with these requests. There is none: the admin
Overview statistics (ADM-25) are for all of Dalan, not one site.

## What changes
- CLI-156 (new): the guide's traffic table keeps only the newest 10 rows and, once a site is followed, shows an "All requests" button to the
  app's page. The app's page (`/dashboard/apps/<name>`, CLI-140) gets a "Requests" card with the same table.
- SITE-45 (new, owner 2026-12-02: "pagination, so neither the server nor the client is overloaded"): the requests API
  gives one page: `after`, `before`, `limit`, never more than the new setting `Sites:TrafficPageSize`, and `older`.
  The Requests card shows 20 a page with "Newer" and "Older" buttons; only the newest page is live.
- CLI-140: five cards (Requests after the app).
- Buttons, not text links (owner, 2026-12-02): "All requests" is a button; docs/UI.md says so.
- New setting: `Sites:TrafficPageSize` (default 20, 5 to 100). The help text of `Sites:TrafficRequests` names the app's
  page. 10 in the guide is a layout choice, not a setting.
