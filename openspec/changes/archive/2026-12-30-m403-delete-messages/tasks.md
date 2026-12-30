Read `design.md` first: section 3 is the contract, section 6 says where the code goes. Parts 2 and 3 can run at the same time.

## 1. Before the work
- [x] 1.1 Check the milestone number and rule IDs again on fresh main; remove `Status: plan only` from the proposal

## 2. Server (`src/Relay`, `src/Plugins/Dalan.Telegram`, their tests)
- [x] 2.1 Failing tests for REL-74, REL-75, REL-76, REL-16, REL-30, REL-52, Q-07, Q-10, LIVE-02, TG-24
- [x] 2.2 Delete one message by the user, with the file rule (REL-74, REL-30)
- [x] 2.3 Clear with one stub, `cleared` and `oldest` (REL-75, REL-16, LIVE-02)
- [x] 2.4 Blank the quotes, also for a bot's delete; read the reply target again after the lock (REL-76, REL-52, TG-24)
- [x] 2.5 The queue forgets, a send and a press check again after `Enqueue`, and the loader skips deleted messages (Q-10, Q-07)

## 3. Client (`client/src`, `client/public`, `client/tests`, `tests/client-e2e`)
- [x] 3.1 Failing tests for CLI-224, CLI-225, CLI-226, CLI-07, CLI-52
- [x] 3.2 `messages.ts`: the floor and the deleted ids; a keyboard on a stub counts (CLI-226, CLI-07)
- [x] 3.3 Delete in the message menu; the reply bar closes when its target goes (CLI-224, CLI-52)
- [x] 3.4 Clear messages in the bot's details; the message box stays in an empty active chat (CLI-225)
- [x] 3.5 Browser tests at 320px, 740 by 360 and desktop, in both languages and themes, with the alignment (`chatDelete.spec.ts`)

## 4. Finish
- [x] 4.1 docs/UI.md (message menu, bot's details, `trash` glyph), docs/PAGES.md (`/@<bot>`), docs/ARCHITECTURE.md (section 9 and the decisions log), `llms.txt` (a message may be gone)
- [x] 4.2 CI green, reviewed, merged; the live site serves it (checked by its files and version; nothing was deleted there)
- [x] 4.3 Archive this change
