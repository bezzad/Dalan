# m111: a site's requests on its own page; the guide shows the last 10

## Why
Step 5 of the site guide ("See the visits", CLI-111) shows every request the server keeps (up to 50), so it gets crowded
(owner, 2026-12-02). The owner asked for a separate place per site with these requests. There is none: the admin
Overview statistics (ADM-25) are for all of Dalan, not one site.

## What changes
- CLI-156 (new): the guide's traffic table keeps only the newest 10 rows and, once a site is followed, shows an "All requests" button to the
  app's page. The app's page (`/dashboard/apps/<name>`, CLI-140) gets a "Requests" card with the same live table and
  every request the server keeps (`Sites:TrafficRequests`, SITE-27).
- CLI-140: five cards (Requests after the app).
- The help text of `Sites:TrafficRequests` names the app's page. No new setting: 10 is a layout choice of the guide.
