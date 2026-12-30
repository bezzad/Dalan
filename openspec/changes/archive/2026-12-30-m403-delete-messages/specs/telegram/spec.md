## MODIFIED Requirements

### Requirement: TG-24 Replies
The send methods SHALL take `reply_parameters` (`message_id`, `allow_sending_without_reply`) or the older `reply_to_message_id`, and send a reply (REL-52). A missing target SHALL get 400 "Bad Request: message to be replied not found", unless `allow_sending_without_reply` is true: then it is sent without the reply. A `Message` that replies SHALL carry `reply_to_message`: the copy, with `from` the bot or the user (empty `first_name` in a send answer), its text or caption and file. When the target was deleted (REL-76) there SHALL be no `reply_to_message`.

#### Scenario: User replies
- **GIVEN** the bot's message 2 "Which session?" and the user's reply to it
- **WHEN** the bot calls `getUpdates`
- **THEN** the message has `reply_to_message` with `message_id` 2, `from.is_bot` true and `text` "Which session?"

#### Scenario: Bot replies
- **GIVEN** user message 3
- **WHEN** the bot calls `sendMessage` with `reply_parameters` `{"message_id":3}`
- **THEN** the result has `reply_to_message.message_id` 3 and the user's history shows the reply

#### Scenario: Target gone
- **WHEN** the bot replies to message 99 that does not exist, once plain and once with `allow_sending_without_reply` true
- **THEN** the first gets 400 "Bad Request: message to be replied not found", the second is sent with no `reply_to_message`

#### Scenario: Target deleted later
- **GIVEN** the bot's message 4 replies to message 3
- **WHEN** message 3 is deleted and the bot edits message 4
- **THEN** the result has no `reply_to_message`
