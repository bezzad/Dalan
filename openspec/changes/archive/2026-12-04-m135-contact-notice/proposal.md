# m135: the admin hears of each contact message

## Why
Owner (2026-12-04): a message from the contact page shows only in Dashboard > Messages. No bell notice, no push, no SMS,
so the admin does not know someone wrote, nor who.

## What changes
- ADM-34: each kept contact message adds a notice (NTF-12) for every admin, pushed at once and sent by SMS when no push
  takes it (NTF-13), like a new bot (REL-59) and a new site (SITE-25). It says who wrote (email; the user's name and id, or
  "visitor") and the start of the text; a tap opens `/dashboard/admin/messages`.
- CLI-177: on the Messages page, "User #11" is a small button to the user's admin page.

## New setting
- `Admin:ContactNoticeLength` (start 100): how many characters of the message the notice shows.
