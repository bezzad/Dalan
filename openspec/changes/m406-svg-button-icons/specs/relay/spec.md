## MODIFIED Requirements

### Requirement: REL-33 Bot status
The server SHALL remember when each bot last called get-updates, through any bot door. A bot is online while a get-updates call of it runs, and for `Relay:BotOnlineSeconds` (start 60) after its last call ended. `GET /api/bots/{bot id}/status` SHALL answer `{"online": bool, "slow": bool (REL-61), "last_seen": time or null}`. The last-seen time SHALL survive a restart (it may be up to `BotOnlineSeconds` older there).

#### Scenario: Polling now
- **WHEN** a bot's get-updates call is waiting
- **THEN** the status is `online` true

#### Scenario: Gone quiet
- **GIVEN** a bot's last get-updates call ended at 12:00
- **WHEN** a user asks at 12:02 with the setting at 60
- **THEN** the status is `online` false and `last_seen` 12:00

#### Scenario: Never polled
- **WHEN** a user asks for a bot that never called get-updates
- **THEN** the status is `online` false and `last_seen` null

#### Scenario: After a restart
- **GIVEN** a bot polled and the server restarted
- **WHEN** a user asks
- **THEN** `last_seen` is not null

#### Scenario: Icons version
- **GIVEN** a bot that had uploaded icons before m406
- **WHEN** a user asks for the status
- **THEN** the answer has no `button_icons_version`

### Requirement: REL-79 An icon on a button
A button of `reply_keyboard` or `inline_keyboard`, sent or edited, SHALL accept `icon`, a text: the SVG itself when it starts with `<`, else a key of `icons` (REL-82). Spaces and a byte order mark around it SHALL be dropped. `icon_only` (start false) needs an `icon`; `text` stays required. The server SHALL NOT judge the drawing. An `icon` that is no text, is empty or cannot be stored SHALL be 400, nothing stored. Unused fields SHALL be left out.

#### Scenario: Inline button
- **WHEN** the bot sends `{"text":"Refresh","icon":"<svg ...>","callback_data":"r"}` with an SVG it never sent before
- **THEN** the answer is 200, and the answer, the history and the stream have the button with a key in `icon`, that key with the same SVG in `icons`, and no `icon_only`

#### Scenario: Reply keyboard
- **WHEN** the bot sends `[[{"text":"Refresh","icon":"<svg ...>","icon_only":true},"Help"]]`
- **THEN** the history has `reply_keyboard` `[["Refresh","Help"]]`, and in `reply_keyboard_options` `icons` `[["1",null]]` and `icon_only` `[[true,false]]`, and the SVG under `1` in the message's `icons`

#### Scenario: With a file
- **WHEN** the bot sends a photo as a multipart form whose `inline_keyboard` has a button with an SVG
- **THEN** the message has the photo, the button and its SVG

#### Scenario: A file as an editor saves it
- **WHEN** the SVG starts with a byte order mark, an XML prolog, a comment and a DOCTYPE, and ends with empty lines
- **THEN** it is taken as an SVG, not as a key

#### Scenario: Not valid
- **WHEN** an `icon` is a number, is empty or only spaces, holds a NUL character or half of a surrogate pair, or `icon_only` is true with no `icon`
- **THEN** each answer is 400, its message names the field, and nothing is stored

#### Scenario: Not the server's work
- **WHEN** the `icon` is `<svg><script>x</script>`, or a text that starts with `<` and is no SVG
- **THEN** the answer is 200 and the same text comes back; the chat decides what it shows (SEC-20, CLI-234)

#### Scenario: Old bot
- **WHEN** a bot sends keyboards with no icon field
- **THEN** the answer, the history and the stream have no `icon`, `icons` or `icon_only`, and a message stored before this change reads the same as before

#### Scenario: Edit
- **GIVEN** a message with a button with SVG A
- **WHEN** the bot edits only that `icon` to SVG B, then edits only the text with the same buttons
- **THEN** both edits succeed and the button has B

#### Scenario: The icon stays with the message
- **GIVEN** a message with icons in both keyboards
- **WHEN** the user deletes it (REL-74), clears the chat (REL-75), a quote in it is blanked (REL-76) or the account is merged (REL-55)
- **THEN** every keyboard that stays has its SVGs, and no other SVG of a removed message is left in the row

## ADDED Requirements

### Requirement: REL-82 One SVG written once
`POST /v1/messages` (also as a form field) and REL-23 SHALL accept `icons`, an object of keys to SVG texts for the buttons of both keyboards of that call. A message SHALL keep each different SVG once, and only those its buttons use. The bot's answers, the `message` of a press, the history and the stream SHALL have them in `icons` with the keys on the buttons, and no `icons` when there is none. An SVG written on a button SHALL get a free key; a given key SHALL stay when it is free.

#### Scenario: Shared
- **GIVEN** `icons` `{"r":"<svg A>"}`
- **WHEN** the bot sends an inline button and a reply button with `icon` "r"
- **THEN** both show key `r`, and the message has `icons` `{"r":"<svg A>"}`

#### Scenario: The same SVG on many buttons
- **WHEN** the bot writes the same SVG on 30 buttons and another one on a button
- **THEN** the message has two entries in `icons`, and the 30 buttons have one key

#### Scenario: Not used
- **WHEN** `icons` has 300 entries and the buttons use two of them
- **THEN** the message keeps only these two

#### Scenario: A key that looks made
- **WHEN** a button has the `icon` "1" with no such key in `icons`, and another button has an SVG
- **THEN** the SVG gets another key than `1`

#### Scenario: Wrong shape
- **WHEN** `icons` is a list, or one of its values is a number
- **THEN** the answer is 400, its message names `icons`, and nothing is stored

#### Scenario: Sent back
- **GIVEN** the answer of a send with two SVGs
- **WHEN** the bot edits the message with the `inline_keyboard` and `icons` of that answer and a new text
- **THEN** the buttons have the same SVGs

### Requirement: REL-83 Size of icons
One SVG a button uses SHALL have at most `Relay:MaxIconSvgKb` (start 64) KB in UTF-8, else 400 `icon_too_big`. The different SVGs that the buttons of one call use SHALL have at most `Relay:MaxMessageIconsKb` (start 256) KB together, else 400 `icons_too_big`. The error SHALL name the field and the limit, and nothing SHALL be stored. There SHALL be no limit on the number of icons of a bot. A lower limit SHALL NOT change stored messages.

#### Scenario: One SVG
- **WHEN** the bot sends an SVG of exactly 64 KB, then one a byte bigger, with Persian letters in its title
- **THEN** the first is 200 and the second is 400 `icon_too_big` whose message has `icon` and `64 KB`

#### Scenario: Together
- **WHEN** the bot sends five different SVGs of 60 KB, then the same SVG of 60 KB on ten buttons
- **THEN** the first is 400 `icons_too_big` whose message has `icons` and `256 KB`, and the second is 200

#### Scenario: Many icons
- **WHEN** a bot sends 500 different icons in many messages
- **THEN** each answer is 200 and each message shows its own

#### Scenario: Admin changes a limit
- **GIVEN** a message with an icon of 30 KB, and an admin sets `Relay:MaxIconSvgKb` to 20
- **WHEN** the history is read, and the bot sends that icon again
- **THEN** the history still has it, and the send is 400 `icon_too_big` with `20 KB`

### Requirement: REL-84 A key with no drawing is not an error
An `icon` that is no SVG and no key of the `icons` of its call SHALL NOT be an error: the message is stored with it and every press works, so the button shows its text. A text over 64 characters that is no SVG SHALL be 400, and the message SHALL say that `icon` takes the SVG text itself. Nothing outside the call SHALL be looked up, also not an icon of an older message.

#### Scenario: A name of the old way
- **WHEN** an old bot sends a button with the `icon` "github" and no `icons`
- **THEN** the answer is 200, the button comes back with `icon` "github", the message has no `icons`, and a press reaches the bot

#### Scenario: A path in place of the SVG
- **WHEN** the `icon` is `icons/refresh.svg`, and then a `data:` address of 400 characters
- **THEN** the first is 200 with no picture, and the second is 400 and says to send the text of the file

#### Scenario: An older message had it
- **GIVEN** a message whose `icons` has `r`
- **WHEN** the bot sends a new message with the `icon` "r" and no `icons`
- **THEN** the new message has no `icons`

### Requirement: REL-85 Icons follow their buttons
An edit SHALL take the SVGs of its inline buttons only from its own call. A reply keyboard SHALL keep its SVGs when the inline buttons or the text change; when both need one key for two SVGs, the edited one SHALL get a free key. An SVG with no button left SHALL leave the message. A new SVG under the same key SHALL be a change; the same SVG under another key SHALL NOT.

#### Scenario: Only the text
- **GIVEN** a message with an inline button with an SVG
- **WHEN** the bot edits it with a new text and the same buttons and `icons`, then with a text and no buttons
- **THEN** the first keeps the SVG, and the second leaves no button (REL-23) and no `icons`

#### Scenario: Only the buttons
- **WHEN** the bot edits with no `text` and a button with a new SVG
- **THEN** the text stays, the new SVG is there and the old one is gone

#### Scenario: Both keyboards
- **GIVEN** a message whose reply button has SVG A under `r`
- **WHEN** the bot edits the inline buttons with SVG B under `r`
- **THEN** the reply button still has A and the inline button has B

#### Scenario: Nothing new
- **WHEN** the bot edits with the same text and buttons, and the same SVG under another key
- **THEN** the answer is 400 `not_modified`

### Requirement: REL-86 A page of messages has a size
A page of REL-16 SHALL end before the message with which the contents of the page pass `Relay:MaxSyncPageKb` (start 2048) KB, but SHALL always have one message when there is one. It SHALL then also have `more` true; a page that was not cut SHALL NOT have the field. The order, `before` and `after` stay as in REL-16, so the next page goes on where this one ended. `pinned` SHALL NOT count.

#### Scenario: Big icons
- **GIVEN** 100 messages, each with 100 KB of other icons
- **WHEN** the user opens the chat and asks for older pages until one comes with no `more`
- **THEN** no page is over the limit, and all 100 messages came once, in order

#### Scenario: Sync
- **GIVEN** the same chat and a client that has version 10
- **WHEN** it asks with `after=10` and goes on with the highest version of each page
- **THEN** no change is missed

#### Scenario: One message over the limit
- **GIVEN** the limit is 256 KB and a message has more than that
- **WHEN** a page reaches it
- **THEN** that page has exactly this message

#### Scenario: Usual chat
- **WHEN** a chat with small messages is read
- **THEN** the page has `limit` messages as before and no `more`

### Requirement: REL-87 History is sent compressed
The answer of REL-16 SHALL be compressed when the browser accepts it, because most messages of a bot carry the same icons. No other answer SHALL change: the live stream (LIVE-01), files and the bot APIs are sent as before.

#### Scenario: The same menu in each message
- **GIVEN** 100 messages with the same 12 icons of Lucide
- **WHEN** the browser reads the history with `Accept-Encoding: gzip, br`
- **THEN** the body has a `Content-Encoding`, is under a tenth of its size without it, and reads the same

#### Scenario: Stream
- **WHEN** a browser that accepts compression opens the live stream
- **THEN** the answer has no `Content-Encoding` and each event arrives at once

### Requirement: REL-88 From a downloaded SVG to a button
A program with only plain HTTP and JSON SHALL put the text of an SVG file on a button with one call: no Dalan library, no other call, key, name, address or panel. `/llms.txt` SHALL have a Python and a curl example for it that run as written. This is the final acceptance of the owner (2027-01-01).

#### Scenario: Lucide
- **GIVEN** the unchanged file `refresh-cw.svg` of Lucide in a folder, a bot token and a user who started the bot
- **WHEN** the Python example of `/llms.txt` runs there, and then the curl example
- **THEN** each makes one request, each answer is 200, and the user's chat shows the drawing on the button in the button's text colour

#### Scenario: A new bot
- **GIVEN** a bot made a minute ago whose owner never opened its page in the panel
- **WHEN** it sends that button
- **THEN** the same drawing shows

## REMOVED Requirements

### Requirement: REL-77 Button icons of a bot
**Reason**: the owner's order of 2027-01-01: an icon is in the message, never registered at Dalan.
**Migration**: put the text of the SVG file in `icon` (REL-79). The calls answer 404. The rows stay in the old table, unread, until a later decision.

### Requirement: REL-78 Limits of button icons
**Reason**: there is no list of icons to limit.
**Migration**: REL-83 limits the size of an SVG and of a message's SVGs, not their number.

### Requirement: REL-80 A message names its icon
**Reason**: a message now carries the drawing.
**Migration**: a name alone is still no error and shows the text (REL-84). To change a picture on an old message, edit the message.

### Requirement: REL-81 Icons for the chat
**Reason**: the chat gets the SVG in the message, so there is no list and no picture address.
**Migration**: none for a bot. An old open page gets 404 and shows the text.
