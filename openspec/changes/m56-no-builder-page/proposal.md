# m56: no Builder page in the dashboard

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
- Admin approval (Identity:AutoBuilder off) stays in Admin > Requests; nothing changes on the server.
- No new settings.
