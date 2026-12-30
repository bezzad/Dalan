# Design: delete one message, clear a chat

## 1. What exists today

| Part | Today | Used here |
|---|---|---|
| Browser memory | `Chats`/`Chat` in `client/src/messages.ts`; gone on reload | Drops deleted messages already (CLI-05) |
| Browser storage | Only the unsent draft and its index (CLI-88, CLI-221). No message is stored | Nothing to erase |
| Service worker | Never caches `/api/` | Nothing to erase |
| Offline sending | None: a failed call shows an error | A delete offline fails in the same way |
| Server | One row per message in `relay.messages`; `ChatService.ChangeAsync` locks the chat, gives a new `version`, writes the outbox event | The base of both new calls |
| Bot's delete | `DELETE /v1/messages/{user}/{id}`, `deleteMessage`, `deleteMessages` (REL-24, TG-17): an empty stub stays | Same stub for the user's delete |
| Take a chat off the list | `DELETE /api/bots/{id}/chat` (REL-58): stops the bot, keeps the messages | Not this feature; unchanged |
| Bot queue | In memory, holds a full copy of the message; `QueueLoader` fills it at start | Must forget deleted messages (Q-10) |
| Tunnel and agent | Carry sites, not bot messages | No change |
| Bot SDK | Dalan has none. A bot uses the HTTP API or a stock Telegram library; `scripts/demo-bot.mjs` stores nothing | No change |

Four holes found while reading, fixed by this change:
1. `QueueLoader` does not look at `Deleted`: after a restart a deleted "received" message goes to the bot again, empty.
2. `reply_to` keeps the text and file of a deleted message (REL-52), in the JSON and in the database.
3. A page of older messages that was read before a delete can bring the message back in an open tab: CLI-05 drops a change to a
   message older than the loaded ones, so no stub blocks the old copy.
4. The sweeper removes stubs too (REL-44). A tab that slept longer never learns of the delete.

## 2. Decisions

1. **Reuse the stub for one message.** Same row change as REL-24 through `ChangeAsync`.
2. **A clear removes the rows and leaves one stub**, at the highest id removed. It takes one version and one event. A stub per
   message was refused: 200 messages would be 200 events, over `Relay:StreamBufferSize` (100), so every stream would drop.
3. **`oldest` in the history answer** (REL-16) is the lowest id the server still holds. A client drops everything below it. That
   covers a clear, a sweep and any time offline, with no new column.
4. **`up_to` in the clear call.** The client sends the newest id it had when the question opened. A message that comes later is
   not removed, and a repeated call removes nothing new.
5. **The user's delete keeps the reply keyboard**, because it is the bot's control, not a message. For one message the stub keeps
   its own `reply_keyboard`, also an empty one (else an old removed keyboard would come back). For a clear the one stub gets the
   chat's newest keyboard. A bot's delete still removes it, as today.
6. **Not optimistic.** The message leaves the screen when the server says yes.
7. **Ids are never used again.** `last_seq`, `last_version`, `last_read_seq`, `state` and `started_at` do not change, only
   `last_version` rises.

## 3. Contract

### Identity
| Id | Where | Note |
|---|---|---|
| bot id + user id | the chat | the user id always comes from the session, never from the call |
| `id` / `message_id` | sequence in the chat | the only id in both calls; the same number the bot sees |
| `update_id` | row id | never sent to the client; a deleted one is not offered again |
| `version` | change counter of the chat | the higher one wins |

### Delete one message (REL-74)
`DELETE /api/bots/{bot id}/messages/{message id}`, no body.

```json
{"id":7,"version":31,"from":"bot","text":"","date":"2026-12-30T08:00:00+00:00","deleted":true}
```
`reply_keyboard` and `reply_keyboard_options` are there too when message 7 had them. The client passes the answer to
`chats.receive`, like the answer to a send.

### Clear (REL-75)
`DELETE /api/bots/{bot id}/messages?up_to=41`

```json
{"id":41,"version":32,"from":"bot","text":"","date":"2026-12-30T08:00:00+00:00","deleted":true,"cleared":true,"reply_keyboard":[["Menu"]]}
```
`cleared` true means: this id and every lower one are gone. It is only in this answer and in its `message` event; it is not stored,
because `oldest` says the same in a sync. With nothing left to remove (every row in the range is
a stub, or there is none) the answer is only `{"id":41,"cleared":true}`, with no event. The server cuts `up_to` to the last id of the
chat: a higher number in the answer would hide messages that are still to come.

### Errors
| Case | Status, code |
|---|---|
| No session; another site | 401; SEC-05 |
| Locked bot with no passkey check (REL-70) | 403 `passkey_required` |
| `up_to` missing or not a number | 400 `bad_request` |
| No chat with this bot | 404 `chat_not_found` |
| Message not in this chat, or swept | 404 `message_not_found`; the client removes it from the screen too |
| Already deleted | 200 with the stub, so a retry is safe |
| Too many calls | 429 `rate_limited` |

### Who may
- The chat's user: every message of that chat, from either side. Also in a stopped chat (REL-58) and with a suspended bot: both
  still show their history. `ChangeAsync` needs an active chat today, so the user's calls need their own check: the chat exists.
- The bot: as today, by its token, only its own chats.
- Another user, the bot's builder or an admin: no call. The access log (ADM-01) records the caller as for every call, with no
  message text. The legal records of rule 13 are not touched.

### Same-time cases
The lock on the chat's row decides the order. All steps are one transaction.

| Case | Result |
|---|---|
| A message is saved after the clear, or has an id above `up_to` | It stays |
| A slow bot answers a deleted message | A new message; it shows. A clear is not a block |
| The bot edits, pins or replies to a deleted message | 404 `message_not_found`, on the Telegram door its 400 |
| A send with `reply_to` while the target is deleted | The target is read again after the lock: 404, or sent without the quote when `allow_sending_without_reply` is set. Move `FindReplyAsync` into `SaveAsync` after `nextSeq` |
| A clear between the commit of a send (or a press) and its place in the queue | The bot must not get it. The clear commits, then calls `Forget`; the send puts it in the queue, then checks that its message still exists and is not deleted, else calls `Forget` too. One of the two always finds it |
| Two devices delete the same message | Both get 200 |
| Two clears | The second finds only its own range |
| get-updates took the message just before | The bot has it; it is not offered a second time |
| An account merge (REL-55) | Rows are gone or stubs; both move as today, nothing comes back |

### Files
- A file the **user** sent, on a message the user deletes: it expires at once (`expires_at = created_at`, as `DeliveryMarks` does)
  unless another message of this bot, not deleted, carries it. Then both downloads answer 404 and the sweep removes the bytes.
- A file the **bot** uploaded keeps its normal expiry: its `file_id` may be in other users' chats. This user cannot open it any
  more (REL-29).
- A bot's delete does not touch files, as today: a bot may delete a user's voice message and then download it.

### Versions
Server and client ship in one binary, so there is no order to keep.
| Pair | Result |
|---|---|
| Old open tab, new server | One delete works. A clear removes one message there until the tab loads the new client (CLI-124) or is loaded again |
| New client, server rolled back | The call fails with an error toast; nothing is hidden |
| Old bot program | No new kind of update, no changed field it needs. A quote of a deleted message is missing, as for a plain message |
| Rollback of the server | Rows and stubs are already valid for the old code |

## 4. What Dalan controls

| Data | Who controls it | After a delete or clear |
|---|---|---|
| History, pins, quotes, unread count | Dalan server | Gone at once |
| Update that waits in the bot's queue | Dalan server | Gone at once, also after a restart |
| User's file on the server | Dalan server | No download at once; bytes gone at the next sweep |
| Open tabs and phones of the user | Dalan client | Gone live; an offline one at its next connect |
| Push already shown on a phone | the phone | Stays until it is dismissed |
| Daily backups | Dalan server | Old archives keep the text until they are pruned (OPS-25). A restore brings back that day, with its messages |
| A file or text the user saved or copied | the user | Not touched |
| Updates the bot already read, its logs, database, files, AI provider | the bot's builder, on their computer | **Dalan cannot see, delete or prove anything here** |

So "both sides" means the one chat that both sides see through Dalan. The interface never says the bot's own copy is gone. Example:
ArcaneBot, another repository, keeps its own daily history files; this change does not touch them.

### Not in this change: a notice to the bot
Telegram does not tell a bot that a user deleted a message of a private chat, so no stock library expects it. A program that reads
`update.message` without a check could break. Today a bot learns it from the "not found" error of its next edit.

If the owner later wants bots to erase their own copies, that is a **new concept** and needs three parts: an update only for bots
that ask for it, a stored list (the queue is in memory and drops an update after 60 seconds, so an offline bot would miss it), and
a call by which the bot confirms. Even then Dalan can only show "the bot says it erased it". It also needs work in each bot's
repository. Nothing in this change blocks it.

## 5. Screens
From the owner's picture (the bot's details over the chat of KalaBot) and `docs/UI.md`. No new page or address.

**Message menu** (`messageMenu()`, `.message-menu`): Reply, Copy, **Delete**. Delete is last, with `--danger` text (`button.danger`) and the `trash`
glyph at the row's end. It shows for both
sides' messages. The menu keeps its place inside the screen with three rows (today it counts on 100px).

**Bot's details** (`dialog.modal.bot-info`): under the link row and Share, one full-width plain button with `--danger` text, 40px,
the new `trash` glyph (24 by 24 line icon in `icon.ts`) and the words. Nothing else moves.

```
              [ X ]
        ( icon )
        KalaBot
   @mofidbot · online
       [ QR ]
 [ https://…      Copy ]
 [       Share         ]   only with a share sheet
 -----------------------
 [ trash  Clear all chat messages ]
```
- Off (`disabled`) when the chat shows no message. While the call runs: disabled with `aria-busy`.
- The dialog scrolls inside itself at 740 by 360.
- The question is `ask(…, danger)` over the details. Cancel goes back to the details. A failure shows as a toast and under the button. After a yes that worked, the details close.

**Empty chat after a clear**: the message box, the command menu and the reply keyboard stay. No Start button while the chat is
active (`started` of REL-13). Today the client shows Start when it holds no message.

**Words** (the label of the clear is the owner's own, 2026-12-30)

| Key | فارسی | English |
|---|---|---|
| `deleteMessage` | حذف پیام | Delete message |
| `deleteMessageConfirm` | این پیام از گفت‌وگوی شما و بات حذف شود؟ این کار برگشت ندارد. اگر بات پیام را قبلاً گرفته باشد، شاید نسخه‌ای نزد خودش داشته باشد. | Delete this message for you and the bot? This cannot be undone. If the bot already got it, its program may have its own copy. |
| `messageDeleted` | پیام حذف شد. | Message deleted. |
| `clearMessages` | پاک‌کردن همه‌ی پیام‌ها | Clear all chat messages |
| `clearMessagesConfirm` | همه‌ی پیام‌های گفت‌وگو با {name} برای شما و بات پاک شوند؟ این کار برگشت ندارد. خود گفت‌وگو و ارتباط با بات می‌ماند. شاید برنامه‌ی بات نسخه‌ای نزد خودش داشته باشد. | Clear all messages with {name} for you and the bot? This cannot be undone. The chat and the link with the bot stay. The bot's program may have its own copy. |
| `messagesCleared` | پیام‌ها پاک شدند. | Messages cleared. |

The menu item uses `delete` ("حذف" / "Delete") when that key fits; the red button of each question says the step itself.

## 6. Where the code goes
- `ChatService`: `DeleteByUserAsync(botId, userId, seq)` and `ClearAsync(botId, userId, upTo)`. One private helper blanks the
  quotes of removed ids (REL-76); the bot's `DeleteAsync` uses it too.
- A blanked quote is `MessageReply` with its `Seq` and `FromBot`, an empty text and no file. No real message is like that, so
  "deleted" is computed and the stored model does not change (no migration).
- The clear stub: the highest row at or below `up_to`, set to `Deleted`, not pinned, `Direction.FromBot`, `Delivery` null, content
  with an empty text and the kept keyboard. Every lower row is deleted.
- One deleted message: a "pending" one becomes "not delivered" in the row, so the sweeper and the loader leave it alone.
- `IUpdateQueue.Forget(botId, userId, predicate of ids)`, called after the commit. It never touches a `chat_moved` update.
- `ChatMessageJson`: `cleared`; `ReplyJson`: `deleted`; `MessagesResponse`: `oldest`.
- `Chat` in `messages.ts`: a `floor` (from `oldest` and `cleared`) and a set of deleted ids, asked in `add` **and** `loadOlder`.

## 7. New settings
None.
