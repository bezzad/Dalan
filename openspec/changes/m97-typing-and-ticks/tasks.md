## 1. Ticks
- [x] 1.1 Failing tests: first hand-out marks "received" with a new version and event; confirm stays quiet; expired received stays received; restart re-queues received (Q-03, Q-07, REL-31, REL-63)
- [x] 1.2 `DeliveryState.Received`, `BotQueue.Take` gives the newly handed-out ids, `DeliveryMarks.MarkReceivedAsync`, `received` in the message JSON, QueueLoader
- [x] 1.3 Client: one or two ticks on the time line of a user message (CLI-152)

## 2. Chat action
- [x] 2.1 Failing tests: gateway, core endpoint, Telegram mapping, live event (REL-62, TG-28, LIVE-11)
- [x] 2.2 `IBotGateway.SendChatActionAsync`, `ChatAction` live event, `Relay:ChatActionSeconds`, `POST /v1/chats/{user id}/action`, Telegram `sendChatAction`
- [x] 2.3 Client: the action line under the bot's name, Persian and English texts (CLI-151)

## 3. Docs and gate
- [x] 3.1 ARCHITECTURE.md, UI.md, DESIGN.md, llms.txt
- [ ] 3.2 CI green on GitHub; review the whole diff; merge; archive m97
