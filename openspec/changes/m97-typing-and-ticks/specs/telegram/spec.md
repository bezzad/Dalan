## ADDED Requirements

### Requirement: TG-28 sendChatAction
`sendChatAction` with `chat_id` and `action` SHALL send the action through the gateway (REL-62) and answer `true`. `typing`, `upload_photo`, `upload_video`, `upload_voice`, `upload_document`, `record_voice` and `record_video` SHALL pass as they are; `record_video_note` SHALL become `record_video`, `upload_video_note` SHALL become `upload_video`, and `choose_sticker` and `find_location` SHALL become `typing`. Another action SHALL get 400 "Bad Request: wrong parameter action in request". A chat that is not active SHALL get the same error as `sendMessage`.

#### Scenario: Typing
- **WHEN** a bot calls `sendChatAction` with the `chat_id` of a user who started it and `action` "typing"
- **THEN** the response is 200 with `"result":true` and the user's stream gets an `action` event "typing"

#### Scenario: Video note
- **WHEN** a bot calls `sendChatAction` with `action` "upload_video_note"
- **THEN** the user's stream gets an `action` event "upload_video"

#### Scenario: Wrong action
- **WHEN** a bot calls `sendChatAction` with `action` "dancing"
- **THEN** the response is 400 and the `description` is "Bad Request: wrong parameter action in request"

## MODIFIED Requirements

### Requirement: TG-09 Other methods get a clear error
A method the adapter does not serve SHALL get 400 with `{"ok":false,"error_code":400,"description":"Bad Request: method <name> is not supported by Dalan"}`, and SHALL do nothing. `deleteWebhook` (no webhook to delete) and `setChatMenuButton` with no `menu_button` or type `commands` or `default` SHALL answer `true` and do nothing. A `web_app` menu button SHALL get 400 "Bad Request: web_app menu button is not supported by Dalan".

#### Scenario: Method Dalan does not have yet
- **WHEN** a bot calls `sendSticker`, `setWebhook` or `noSuchMethod`
- **THEN** the response is 400 and the `description` names the method and says "not supported by Dalan"

#### Scenario: Start of polling
- **WHEN** a bot calls `deleteWebhook`
- **THEN** the response is 200 with `"result":true`

#### Scenario: Typing
- **WHEN** a bot calls `sendChatAction` with `chat_id` and `action` "typing"
- **THEN** the response is 200 with `"result":true`, and the user sees it (TG-28)

#### Scenario: Commands menu button
- **WHEN** a bot calls `setChatMenuButton` with `menu_button` `{"type":"commands"}`
- **THEN** the response is 200 with `"result":true`

#### Scenario: Mini App menu button
- **WHEN** a bot calls `setChatMenuButton` with `menu_button` of type `web_app`
- **THEN** the response is 400 and the `description` says "not supported by Dalan"

