## ADDED Requirements

### Requirement: CLI-144 The bot guide never stops a bot by surprise
In step 2 of `/guide/bot`, a builder SHALL make a new bot on the page (username and name, then "Create bot") and SHALL see its first token there; making it SHALL change no other bot. While the builder's bot list loads, step 2 SHALL show no button, so the page never changes under a click. The guide SHALL never choose an existing bot by itself: "Use one of my bots" SHALL open a list with no bot chosen. Only after the builder chooses a bot SHALL steps 3 and 4 show it and step 2 show a red "Replace token" button; its question SHALL name the bot and say it stops until the new token is put in it. Until a bot is made or chosen, step 4 SHALL show `@your_bot`.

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
