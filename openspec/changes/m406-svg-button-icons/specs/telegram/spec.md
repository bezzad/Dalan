## MODIFIED Requirements

### Requirement: TG-31 Icons on buttons
A button of `keyboard` and of `inline_keyboard` SHALL take Dalan's own fields `icon` (an SVG text, or a key of TG-32) and `icon_only`, by the rules of REL-79, REL-83 and REL-84. A wrong one SHALL be 400 with a `description` that names the field, and the limit when a size is wrong, nothing stored. A returned `Message` and the `message` of a `callback_query` SHALL carry them on inline buttons, and leave them out when unused. `icon_custom_emoji_id` SHALL stay ignored.

#### Scenario: Both keyboards
- **WHEN** the bot sends a button with `icon` `<svg ...>` in a `keyboard`, and with `callback_data` in an `inline_keyboard`
- **THEN** the user's history has the SVG for both

#### Scenario: Press on an icon alone
- **GIVEN** a reply button with text "Refresh", an SVG and `icon_only` true
- **WHEN** the user presses it
- **THEN** the bot's next update is a message with the text "Refresh"

#### Scenario: Wrong field
- **WHEN** `icon` is a number or empty, `icon_only` is true with no `icon`, or an SVG is a byte over `Relay:MaxIconSvgKb`
- **THEN** the answer is 400, its `description` names the field (and `64 KB` for the size), and nothing is stored

#### Scenario: A name of the old way
- **WHEN** a button has the `icon` "github" and there is no `icons`
- **THEN** the message is stored and the button has no picture

#### Scenario: Telegram's own icon
- **WHEN** a button has `icon_custom_emoji_id` "5368324170671202286" and no `icon`
- **THEN** the message is stored with no icon

#### Scenario: A stock library
- **WHEN** the real `Telegram.Bot` client gets a press on a button that has an icon
- **THEN** it reads the update as before

## ADDED Requirements

### Requirement: TG-32 Shared icons in reply_markup
`reply_markup` of a send, a file send and an edit SHALL take Dalan's own field `icons` beside `inline_keyboard` or `keyboard`, as REL-82: keys to SVG texts for the buttons of that markup. It SHALL work in a JSON body and as a JSON string in a form. A returned `reply_markup` SHALL have `icons` with the SVGs of its inline buttons, and no such field when there is none. A bot that sends a returned `reply_markup` back in an edit SHALL keep its icons.

#### Scenario: Shared
- **WHEN** the bot sends `{"inline_keyboard":[[{"text":"A","icon":"r","callback_data":"a"},{"text":"B","icon":"r","callback_data":"b"}]],"icons":{"r":"<svg ...>"}}`
- **THEN** both buttons have the SVG, and the returned `reply_markup` has it once

#### Scenario: In a form
- **WHEN** the bot calls `sendPhoto` as a form with that `reply_markup` as a JSON string
- **THEN** the photo's buttons have the SVG

#### Scenario: The three edits
- **GIVEN** the `reply_markup` of a returned message with icons
- **WHEN** the bot sends it back unchanged with `editMessageText`, `editMessageCaption` of a file message and `editMessageReplyMarkup` with one more button
- **THEN** each edit succeeds and the buttons keep their SVGs

#### Scenario: Only what is shown there
- **GIVEN** a message sent by the core API with an inline button and a reply button, each with its own SVG
- **WHEN** the user presses the inline button and the bot reads it on the Telegram door
- **THEN** `reply_markup.icons` has only the SVG of the inline button

#### Scenario: No icon
- **WHEN** the bot sends a keyboard with no icon
- **THEN** the returned JSON is the same as before this change
