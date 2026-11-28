# m56: no Builder page in the dashboard, one admin Requests page

## Why
The owner (2026-11-28, screenshot): the dashboard has a "Developer" (Builder) page that only says "your phone is
verified, you can build". It has no action and is confusing. Since AUTH-39 a verified phone is enough to build, so
the page has no job left. What a user who cannot build yet must do belongs where they try to build.

## What changes
- CLI-23 (modified): no Builder section. My bots and My apps show the next step (verify the phone, refused, or
  closed) to a user who cannot build yet. A link that asks to verify the phone opens Profile.
- CLI-77 (modified): the Building group has only Access keys (approved builder or admin). `/account/builder` and
  `/dashboard/builder` open My bots.
- CLI-81 (modified): My bots and My apps are in the menu for every user.
- CLI-118 (new): the owner asked (2026-11-28) to check every page for empty or old parts. Admin "Requests" was only
  builder requests, which never come while `Identity:AutoBuilder` is on (the default), so it was always empty. It now
  holds the showcase requests too, and the separate admin Showcase page is gone. The overview's Sites card no longer
  links to the overview itself.
- Texts no screen uses any more are removed. docs/PAGES.md: a short map of every page, for the next session.
- Nothing changes on the server.
- No new settings.
