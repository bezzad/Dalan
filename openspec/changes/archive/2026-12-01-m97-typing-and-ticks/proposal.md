# m97: "typing…" in the chat, and ticks on the user's messages

## Why
Builders who moved their Telegram bots to Dalan say their users cannot tell if a message reached the bot, or if the bot
is answering. Telegram shows "typing…" (`sendChatAction`) and ticks. Dalan answers `sendChatAction` with `true` and
does nothing (TG-09), and shows only the "not delivered" mark (CLI-20).

## What changes
- REL-62, TG-28, LIVE-11, CLI-151: a bot's chat action ("typing", "sending a photo", ...) reaches the user's open
  streams as a live event and shows under the bot's name in the chat header for `Relay:ChatActionSeconds` (start 5),
  or until the bot's next message. Not stored. Dalan's own Bot API gets `POST /v1/chats/{user id}/action`.
- Q-03, Q-07, REL-31, REL-63, CLI-152: a user message gets one tick when it is saved and two ticks when the bot got it
  from get-updates ("received", the first hand-out, not the later confirm). "Received" takes a new version and an
  event, so the second tick comes live and after a sync. A message the bot received but never confirmed stays
  "received" after its expiry (it was "not delivered").
- TG-09: `sendChatAction` leaves the "do nothing" list.
- New setting: `Relay:ChatActionSeconds` (5). Delivery state `Received` (3); no migration (an int column).
- Docs: ARCHITECTURE.md (decision 41 and section 6), UI.md (header line, ticks), llms.txt, DESIGN.md.
