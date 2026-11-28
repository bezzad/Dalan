# m47: delete a chat from my list

## Why
The owner (2026-11-28): the Chats list shows every bot the user ever wrote to, also other people's bots, and there is
no way to take one off the list. "These chats are not mine, they should not be in my dashboard."

## What changes
- REL-58 (new): `DELETE /api/bots/{id}/chat` stops the user's chat with the bot. It leaves the user's list at once,
  the bot can no longer write to the user (`chat_not_active`), and `started` is false again. The messages stay for the
  admin until the normal history expiry (legal duty, rule 13). A new message from the user starts the chat again.
- REL-13, REL-14: `started` and the list count only active chats.
- CLI-108 (new; first numbered CLI-103, which the home page look already had): each row of the Chats list has a "Delete chat" button that asks first.

No new setting.
