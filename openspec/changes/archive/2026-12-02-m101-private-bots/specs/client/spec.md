## ADDED Requirements

### Requirement: CLI-154 The private switch
A bot's page (CLI-49) SHALL have a "Private" switch (REL-64) with one line under it: "Only you can find and chat with this bot." Turning it on SHALL ask first, saying that other people's chats with the bot stop and it leaves the showcase; turning it off SHALL not ask. While it is on, the showcase part SHALL say a private bot is not listed and SHALL have no ask button.

#### Scenario: Turn on
- **WHEN** the builder turns on "Private" and confirms
- **THEN** the switch is on and the showcase part says a private bot is not listed

#### Scenario: Cancel
- **WHEN** the builder turns on "Private" and cancels
- **THEN** nothing is sent and the switch stays off
