## ADDED Requirements

### Requirement: TG-31 Icons on buttons
A button of `keyboard` and of `inline_keyboard` SHALL take Dalan's own fields `icon` and `icon_only` (REL-79). A wrong one SHALL be 400 with a `description` that names the field, nothing stored. A returned `Message` and the `message` of a `callback_query` SHALL carry them on inline buttons, and leave them out when unused. `icon_custom_emoji_id` SHALL stay ignored and never be read as a name.

#### Scenario: Both keyboards
- **WHEN** the bot sends the button `{"text":"Pull Requests","icon":"github"}` in a `keyboard`, and with `callback_data` in an `inline_keyboard`
- **THEN** the user's history has the icon in both, and the returned inline button has `icon` "github"

#### Scenario: Press on an icon alone
- **GIVEN** a reply button `{"text":"Pull Requests","icon":"github","icon_only":true}`
- **WHEN** the user presses it
- **THEN** the bot's next update is a message with the text "Pull Requests"

#### Scenario: Wrong field
- **WHEN** `icon` is `Git Hub` or a number, or `icon_only` is true with no `icon`
- **THEN** the answer is 400, its `description` names the field, and nothing is stored

#### Scenario: Telegram's own icon
- **WHEN** a button has `icon_custom_emoji_id` "5368324170671202286" and no `icon`
- **THEN** the message is stored with no icon

#### Scenario: A stock library
- **WHEN** the real `Telegram.Bot` client gets a press on a button that has an icon
- **THEN** it reads the update as before

## MODIFIED Requirements

### Requirement: TG-08 Reply keyboard
`sendMessage` and the file methods SHALL accept `reply_markup` as JSON or a JSON string. `ReplyKeyboardMarkup` SHALL become the reply keyboard (REL-17), rows as sent, a button a string or `text`, `style` and icon (TG-31), with `is_persistent`, `resize_keyboard`, `one_time_keyboard`. `ReplyKeyboardRemove` removes it; `InlineKeyboardMarkup` is TG-14. `input_field_placeholder`, `selective` and `icon_custom_emoji_id` are ignored. Other markup: 400 with a `description`, nothing stored.

#### Scenario: Keyboard as an object
- **WHEN** the bot posts JSON with `"reply_markup":{"keyboard":[[{"text":"Yes"},"No"],["Cancel"]],"resize_keyboard":true}`
- **THEN** the user's history has the message with the keyboard `[["Yes","No"],["Cancel"]]` and `resize` true

#### Scenario: Style and options kept
- **WHEN** the bot sends a keyboard with rows of 5, 4 and 3 buttons, the last `{"text":"➕","style":"success"}`, with `is_persistent` and `one_time_keyboard` true
- **THEN** the user's history has the same three rows, `success` on the last button, `persistent` and `one_time` true

#### Scenario: Keyboard as a string in a form
- **WHEN** the bot posts a form whose `reply_markup` field is the same JSON as text
- **THEN** the message has the same keyboard

#### Scenario: Remove the keyboard
- **WHEN** the bot sends `"reply_markup":{"remove_keyboard":true}`
- **THEN** the message in the user's history has an empty `reply_keyboard`

#### Scenario: Markup Dalan does not have
- **WHEN** the bot sends a `force_reply`, a button with `request_contact`, or `reply_markup` that is not JSON
- **THEN** the response is 400 and nothing is stored

#### Scenario: Keyboard over the limits
- **WHEN** the bot sends a keyboard with more buttons than `Relay:MaxKeyboardButtons`, or a button with the style `pink`
- **THEN** the response is 400 and nothing is stored

### Requirement: TG-14 Inline keyboard and button presses
An `InlineKeyboardMarkup` (buttons: `text`, optional `style` and icon (TG-31), and `callback_data`, `url` or a `switch_inline_query*` kind) SHALL become the inline keyboard (REL-20); a switch kind a `switch_query` button with its query (empty when missing); other kinds 400. A sent or edited `Message` SHALL carry it in `reply_markup`, `style` too, a switch as `switch_inline_query_current_chat`. A press (REL-21) SHALL reach `getUpdates` as `callback_query`: `id`, `from`, `message`, `chat_instance`, `data`.

#### Scenario: Press
- **GIVEN** the bot sent a message with a button whose `callback_data` is "y", and the user pressed it
- **WHEN** the bot calls `getUpdates`
- **THEN** the result equals the saved example `callbackQuery.json`

#### Scenario: Style kept
- **WHEN** the bot sends an inline button `{"text":"🗑","callback_data":"d","style":"danger"}`
- **THEN** the returned `Message` and the user's history have the button with `style` `danger`

#### Scenario: Switch button
- **WHEN** the bot edits a message with a button `{"text":"✏️","switch_inline_query_current_chat":"\nBuy milk"}`
- **THEN** the edit succeeds, the returned `reply_markup` has that button, and the user's history has it with `switch_query` "\nBuy milk"

#### Scenario: Button kind Dalan does not have
- **WHEN** the bot sends an inline button with `login_url`
- **THEN** the response is 400 and nothing is stored
