# m65: read, unread, delete and clear in the inbox

## Why
The owner (2026-11-29): the inbox has no read and unread state a user can see or change, no way to delete one
notice, and no way to clear it. On the inbox page a read notice may stay (shown as read), but the bell must not show
it again once it is read.

## What changes
- NTF-12 (changed): `GET /api/inbox?unread=true` lists only unread notices.
- NTF-14 (new): `POST /api/inbox/read` also takes `{"ids": [...], "read": true|false}` to mark chosen notices read or
  unread. `DELETE /api/inbox/{id}` deletes one own notice; `DELETE /api/inbox?up_to=<id>` deletes every own notice up
  to that id (clear all).
- CLI-96 (changed): the bell lists only unread notices and marks only the ones it showed read, so a read notice never
  comes back there. Its panel links to the inbox page.
- CLI-127 (new): the inbox page `/dashboard/inbox` (Account group): every notice, read ones grey, unread bold; per
  notice "Mark read" or "Mark unread" and "Delete"; "Mark all read" and "Clear all" (with a confirm).
- No new settings.
