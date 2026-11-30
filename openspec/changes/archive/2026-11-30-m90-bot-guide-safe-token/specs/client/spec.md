## ADDED Requirements

### Requirement: CLI-144 The bot guide never stops a bot by surprise
In step 2 of `/guide/bot`, a builder SHALL make a new bot on the page and see its first token there, with no change to any other bot. While the bot list loads, step 2 SHALL show no button. The guide SHALL never choose an existing bot by itself; only a bot the builder chooses SHALL show in steps 3 and 4 and get a red "Replace token" button, whose question names the bot.

#### Scenario: The list is still loading
- **GIVEN** a builder whose bot list has not come yet
- **WHEN** `/guide/bot` opens
- **THEN** step 2 says it is loading and has no button

#### Scenario: A new bot
- **GIVEN** a builder who has the bot `mofidbot`
- **WHEN** they open `/guide/bot`, type `weather_bot` and "Weather" and press "Create bot"
- **THEN** the token of `weather_bot` shows as dots, step 4 shows `/@weather_bot`, and no token of `mofidbot` is replaced

#### Scenario: An existing bot only by choice
- **GIVEN** a builder who has the bot `mofidbot`
- **WHEN** `/guide/bot` opens
- **THEN** no bot is chosen, step 2 has no "Replace token" button, and step 4 shows `/@your_bot`
- **WHEN** they press "Use one of my bots" and choose `@mofidbot`, then "Replace token"
- **THEN** the question names `@mofidbot`, and only after yes is its token replaced

## MODIFIED Requirements

### Requirement: CLI-143 Dalan asks in its own box
The client SHALL never use the browser's `confirm()`, `alert()` or `prompt()`. Every question before a step with no way back, and a bot's `show_alert` text, SHALL show in Dalan's own modal box (docs/UI.md). A question SHALL have Cancel, with the focus, and the step's own word, red when it removes something.

#### Scenario: New token
- **WHEN** the builder presses "New token" on a bot's own page (`/bots/<username>`)
- **THEN** Dalan's own box asks "With a new token the old one stops at once. Go on?" with Cancel and "New token"
- **AND** the browser's "dalanet.ir says" box never shows

#### Scenario: Cancel sends nothing
- **GIVEN** the box asks before a key is deleted
- **WHEN** the user presses Cancel, presses Esc or presses outside the box
- **THEN** the box closes and the key stays

#### Scenario: A bot's alert
- **WHEN** a bot answers a button press with `show_alert` and a text
- **THEN** the text shows in Dalan's own box with Close

### Requirement: CLI-111 The bot and site guides are setup flows
`/guide/site` and `/guide/bot` SHALL show every step at once, numbered down the start side (owner, 2026-11-28, after ngrok). Site: pick a device, make a key, run it with a live "waiting" box, keep it online, live traffic (SITE-27). Bot: pick a library, the token, run it with a live "waiting" box, the link, keep it running. A key or token SHALL show as dots until the eye is pressed.

#### Scenario: Site flow
- **GIVEN** a builder with no site online
- **WHEN** `/guide/site` opens in Persian or in English
- **THEN** five numbered steps show; Docker gives `docker build -t dalan <site>/agent.Dockerfile`; "Make a key" shows `dalan login` with dots until the eye; step 3 says it waits; the traffic table says requests show up here

#### Scenario: The app comes online
- **GIVEN** the builder's site `mysite` is online and has a request
- **WHEN** the site flow is open
- **THEN** the waiting box shows `mysite` with its address, and the table shows the request's path and client address

#### Scenario: Bot flow
- **WHEN** a builder with the online bot `mofidbot` picks grammY in `/guide/bot` and chooses `@mofidbot` in step 2 (CLI-144)
- **THEN** the install line is `npm install grammy`, the code points at Dalan's Bot API, the run line is `node bot.mjs`, and the waiting box shows `@mofidbot` online

#### Scenario: A visitor
- **WHEN** a visitor opens `/guide/bot`
- **THEN** every step shows, and the token step has a Log in button
