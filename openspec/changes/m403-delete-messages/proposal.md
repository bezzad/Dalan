# m403: a user deletes a message, or clears a bot chat

Status: plan only

Built so far: the server, the queue, the sync and the client's message store (tasks 2.x and 3.2). The line above stays until the screens
(CLI-224, CLI-225) have their tests; the PR of the screens removes it.

## Why
A bot can delete a message (REL-24, TG-17). The user cannot. The owner wants two things in a bot chat (2026-12-30): delete one
chosen message, and clear every message of the chat, from both sides, without losing the chat or the link with the bot.

## What Changes
- The user deletes any one message of their own chat, theirs or the bot's: message menu, then **Delete**.
- The user clears all messages of the chat: bot's details, then **Clear messages**. The chat stays in the list, the bot can still
  write, and the reply keyboard, the command menu and the unsent draft stay.
- There is one stored copy of a chat, so one delete works for both sides. All devices of the user follow, also one that was offline.
- A deleted message that still waits for the bot is never given to it. Quotes of a deleted message lose its text.
- Copies the bot's own program already made are outside Dalan. The confirm box says so. See `design.md`, "What Dalan controls".

No migration, no new table, no new event type, no new setting. No change in the agent, the tunnel or another repository.

## Capabilities
### Modified Capabilities
- `relay`: REL-74, REL-75, REL-76 (new); REL-16, REL-30, REL-52
- `bot-queue`: Q-10 (new); Q-07
- `live-updates`: LIVE-02
- `telegram`: TG-24
- `client`: CLI-224, CLI-225, CLI-226 (new); CLI-07, CLI-52

## Impact
Relay (`Chats`, `Queue`, `ClientApi`), the Telegram adapter only through the contract, the client's chat and the bot's details.
