## ADDED Requirements

### Requirement: CLI-128 Bot status light
The bot's icon SHALL have a small round light at its bottom right, in both directions: green when the bot is online, orange when it is slow, red when it is offline (REL-33, REL-61). The light's label and title SHALL say it in words. It SHALL be in the chat header (shown after the first status), the chat list, My bots and the bot's page. The chat header, the chat list and My bots SHALL ask again every `status_refresh_seconds` (REL-18) and change only the lights.

#### Scenario: Three colors
- **WHEN** the status is online, online and slow, or offline
- **THEN** the light is green "Online", orange "Slow", or red "Offline"

#### Scenario: Live
- **GIVEN** the chat list shows a green light for `@shop`
- **WHEN** the bot stops and the list asks again after it is offline
- **THEN** its light is red, with no new list drawn
