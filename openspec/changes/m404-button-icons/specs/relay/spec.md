## ADDED Requirements

### Requirement: REL-77 Button icons of a bot
Under `/api/builder/bots/{id}/button-icons` the owner or an admin (else 404 `bot_not_found`) SHALL list (`GET`), add (`PUT /{name}`, raw SVG or PNG, 201), replace (`?replace=true`), change (`PATCH /{name}`: `name`, `tint`) and remove (`DELETE /{name}`) the icons of a bot. A name SHALL match `^[a-z0-9][a-z0-9_-]{0,31}$` (400 `bad_icon_name`) and be unique in its bot (409 `icon_name_taken`). `tint` starts true. Each change SHALL be in the audit log as `bot.button_icon`.

#### Scenario: Add and list
- **WHEN** the owner sends an SVG to `/button-icons/github`
- **THEN** the answer is 201 with `name` "github", `tint` true and a `url`, and the list has it with `max` 50 and `max_kb` 50

#### Scenario: Same name
- **GIVEN** bot A has `github`
- **WHEN** the owner adds `github` to bot A again, and to bot B
- **THEN** the first answer is 409 `icon_name_taken` with the old picture kept, and the second is 201

#### Scenario: Replace
- **WHEN** the owner sends a PNG to `/button-icons/github?replace=true`
- **THEN** the answer is 200, `tint` stays, the `url` is new and the old address answers 404; for a missing name it is 404 `icon_not_found`

#### Scenario: Rename and look
- **GIVEN** the icons `github` and `gitlab`
- **WHEN** the owner sends `{"name":"gh","tint":false}` for `github`, then `{"name":"gitlab"}` for `gh`
- **THEN** the first answer has the new name and look with the same `url`, and the second is 409 `icon_name_taken`

#### Scenario: Bad name
- **WHEN** the name is `GitHub`, `-a`, `a.b` or has 33 characters
- **THEN** the answer is 400 `bad_icon_name` and nothing changes

#### Scenario: Another owner
- **WHEN** builder B lists, adds, replaces, changes or removes an icon of builder A's bot
- **THEN** each answer is 404 `bot_not_found` and nothing changes

#### Scenario: Audit
- **WHEN** the owner adds, replaces, renames and removes an icon
- **THEN** the audit log has four `bot.button_icon` lines with the icon's name and no file content

### Requirement: REL-78 Limits of button icons
A bot SHALL have at most `Relay:MaxButtonIcons` (start 50) icons, else 409 `icon_limit`; a file SHALL have at most `Relay:MaxButtonIconKb` (start 50) KB, else 400 `icon_too_big`. The count and the write SHALL be one transaction under a lock of the bot's row, so uploads at the same time never pass the limit. A limit set lower SHALL keep the icons that exist. A refused call SHALL change nothing. Deleting the bot (REL-49) SHALL remove its icons.

#### Scenario: Two at the same time
- **GIVEN** a bot with 49 icons
- **WHEN** two new names are sent at the same time
- **THEN** one answer is 201, the other is 409 `icon_limit`, and the bot has 50 icons

#### Scenario: Same new name at the same time
- **WHEN** `github` is added twice at the same time
- **THEN** one answer is 201, the other is 409 `icon_name_taken`

#### Scenario: Size
- **WHEN** the owner sends a file of exactly 50 KB, then one a byte bigger
- **THEN** the first is 201 and the second is 400 `icon_too_big`

#### Scenario: Limit made lower
- **GIVEN** a bot with 3 icons, and an admin sets `Relay:MaxButtonIcons` to 2
- **WHEN** the owner replaces one icon and adds a new one
- **THEN** the replace is 200, the new one is 409 `icon_limit`, and the 3 icons stay

#### Scenario: Bot deleted during an upload
- **WHEN** the bot is deleted while its new icon is being converted
- **THEN** the upload answers 404 `bot_not_found` and the bot has no icon rows

### Requirement: REL-79 An icon on a button
A button of `reply_keyboard` or `inline_keyboard`, sent or edited, SHALL accept `icon` (a name, REL-77) and `icon_only` (start false); `text` stays required. A bad name shape, or `icon_only` with no `icon`, SHALL be 400 `bad_keyboard`, nothing stored. They SHALL be stored and returned: on the inline button, and for a reply keyboard as `icons` and `icon_only` in `reply_keyboard_options`, in the shape of the rows. Unused, they SHALL be left out, so the JSON is the same as before.

#### Scenario: Inline button
- **WHEN** the bot sends `{"text":"Pull Requests","icon":"github","callback_data":"prs"}`
- **THEN** the answer, the history and the stream have the button with `icon` "github" and no `icon_only`

#### Scenario: Reply keyboard
- **WHEN** the bot sends `[[{"text":"Pull Requests","icon":"github","icon_only":true},"Help"]]`
- **THEN** the history has `reply_keyboard` `[["Pull Requests","Help"]]`, `icons` `[["github",null]]` and `icon_only` `[[true,false]]`

#### Scenario: Not valid
- **WHEN** a button has the icon `GitHub`, an empty icon, or `icon_only` true with no icon
- **THEN** the answer is 400 `bad_keyboard` and nothing is stored

#### Scenario: Old bot
- **WHEN** a bot sends keyboards with no icon field
- **THEN** the answer, the history and the stream have no `icon`, `icons` or `icon_only`, and a message stored before this change reads the same as before

#### Scenario: Edit
- **GIVEN** a message with a button with `icon` "github"
- **WHEN** the bot edits only that icon to "gitlab", then edits only the text with the same buttons
- **THEN** both edits succeed and the button has "gitlab"

#### Scenario: The icon stays with the message
- **GIVEN** a message with icons in both kinds of keyboard
- **WHEN** a quote in it is blanked (REL-76), the chat is cleared (REL-75) or its account is merged (REL-55)
- **THEN** every keyboard that stays has its icons

### Requirement: REL-80 A message names its icon
A message SHALL keep only the name of an icon, never the picture. A name the bot does not have SHALL NOT be an error: the message is stored and sent as always. So a replaced icon SHALL show its new picture on old messages too, and a removed or renamed one SHALL leave the button's text there. No change of an icon SHALL change a message, its `version` or what a press does.

#### Scenario: Unknown name
- **WHEN** the bot sends a button with the icon `nothere`
- **THEN** the answer is 200, the history has the button with `icon` "nothere", and a press reaches the bot

#### Scenario: Icon added later
- **GIVEN** that message
- **WHEN** the owner adds the icon `nothere`
- **THEN** the message has the same `version`, and the bot's icon list (REL-81) has the name

#### Scenario: Icon removed
- **GIVEN** a message with an inline button with the icon `github`
- **WHEN** the owner removes `github`
- **THEN** the message is unchanged, a press still reaches the bot with the same `data`, and the bot may send `github` again without an error

### Requirement: REL-81 Icons for the chat
`GET /api/bots/{id}/button-icons` SHALL give a user who may find the bot (REL-13, REL-64, REL-70) its `version` and `icons` (`name`, `tint`, `url`). The version SHALL grow with each change, and be 0 with no icons for a suspended bot. `GET /button-icons/{bot id}/{key}.png` SHALL need no session and give the PNG with `Cache-Control: private, max-age=31536000, immutable`; `key` SHALL be 128 random bits, new for each picture. Any other key, or a deleted or suspended bot: 404 with `no-store`.

#### Scenario: List and picture
- **GIVEN** a bot with `github`
- **WHEN** a user reads the list and then its `url` with no session
- **THEN** the picture is a PNG of `Relay:ButtonIconPixels` on both sides with that `Cache-Control`

#### Scenario: Version
- **WHEN** the owner adds, replaces, renames, changes the look of and removes an icon
- **THEN** the `version` of the list and `button_icons_version` of the status (REL-33) are the same and higher after each step

#### Scenario: Private and locked bot
- **WHEN** another user asks for the list of a private bot, and its owner with no passkey check for a locked bot
- **THEN** the answers are 404 `bot_not_found` and 403 `passkey_required`

#### Scenario: Suspended bot
- **GIVEN** a bot with icons is suspended
- **WHEN** a user reads the status, the list and an old picture address
- **THEN** the version is 0, the list is empty and the picture is 404; after the suspension ends, all three are as before

#### Scenario: A guessed address
- **WHEN** someone asks for a key of another bot, or an unknown key
- **THEN** the answer is 404 with `Cache-Control: no-store`

## MODIFIED Requirements

### Requirement: REL-17 Reply keyboard
`POST /v1/messages` SHALL accept an optional `reply_keyboard` (rows of buttons: a text or `{"text", "style"}`, icons: REL-79) and flags `reply_keyboard_persistent`, `_resize`, `_one_time` (default false). It SHALL be stored and returned in history and the stream: `reply_keyboard` as rows of texts, plus `reply_keyboard_options` (flags, `styles`, icons) when one is set. Rows keep order and size. Over `Relay:MaxKeyboardButtons` (100) or `Relay:MaxButtonTextLength` (64), or a bad style: 400 `bad_keyboard`.

#### Scenario: Bot sends a keyboard
- **WHEN** the bot posts a message with `"reply_keyboard":[["Yes","No"],["Cancel"]]`
- **THEN** the response has the same keyboard and the user's history returns that message with the same keyboard and no `reply_keyboard_options`

#### Scenario: Rows, style and flags kept
- **WHEN** the bot posts rows of 5, 4 and 3 buttons, the last one `{"text":"➕","style":"success"}`, with `reply_keyboard_resize` true
- **THEN** the user's history has three rows of 5, 4 and 3 texts, and `reply_keyboard_options` has `resize` true, `persistent` false, `one_time` false and `success` at row 3, button 3, null elsewhere

#### Scenario: Message without a keyboard
- **WHEN** the bot posts a message without `reply_keyboard`
- **THEN** the message in the user's history has no `reply_keyboard` field

#### Scenario: Remove the keyboard
- **WHEN** the bot posts a message with `"reply_keyboard":[]`
- **THEN** the message in the user's history has `reply_keyboard` as an empty list

#### Scenario: Keyboard over the limits
- **WHEN** the bot posts a keyboard with too many buttons, an empty button text, a too long button text, or the style `pink`
- **THEN** the response is 400 `bad_keyboard` and nothing is stored

### Requirement: REL-20 Inline keyboard
`POST /v1/messages` SHALL accept an optional `inline_keyboard`: rows of buttons with `text`, optional `style` and icon (REL-79), and one of `callback_data` (1 to `Relay:MaxCallbackDataBytes` bytes, 64), `url` (http(s), up to `Relay:MaxButtonUrlLength`, 2048) or `switch_query` (up to `Relay:MaxTextLength`; a tap puts `@username` and it in the input). Count and text follow REL-17. It SHALL be stored and returned in history and the stream with `style`. A broken one: 400 `bad_keyboard`, nothing stored.

#### Scenario: Bot sends inline buttons
- **WHEN** the bot posts a message with `"inline_keyboard":[[{"text":"Yes","callback_data":"y","style":"danger"},{"text":"Site","url":"https://dalanet.ir"}]]`
- **THEN** the user's history has the message with the same buttons, the first with `style` `danger`, the second with no `style`

#### Scenario: Fill button
- **WHEN** the bot posts a button `{"text":"Edit","switch_query":"todo 7 "}`
- **THEN** the user's history has the button with `switch_query` "todo 7 "

#### Scenario: Broken button
- **WHEN** a button has two of `callback_data`, `url` and `switch_query`, none, data over the limit, a `url` that is not http or https, or an unknown style
- **THEN** the response is 400 `bad_keyboard` and nothing is stored

### Requirement: REL-33 Bot status
The server SHALL remember when each bot last called get-updates, through any bot door. A bot is online while a get-updates call of it runs, and for `Relay:BotOnlineSeconds` (start 60) after its last call ended. `GET /api/bots/{bot id}/status` SHALL answer `{"online": bool, "slow": bool (REL-61), "last_seen": time or null, "button_icons_version": number (REL-81)}`. The last-seen time SHALL survive a restart (it may be up to `BotOnlineSeconds` older there).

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
- **GIVEN** a bot whose owner added one button icon
- **WHEN** a user asks for the status
- **THEN** `button_icons_version` is more than 0, and it is 0 for a bot that never had one
