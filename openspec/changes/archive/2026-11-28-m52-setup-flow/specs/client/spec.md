## ADDED Requirements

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
- **WHEN** a builder with the online bot `mofidbot` picks grammY in `/guide/bot`
- **THEN** the install line is `npm install grammy`, the code points at Dalan's Bot API, the run line is `node bot.mjs`, and the waiting box shows `@mofidbot` online

#### Scenario: A visitor
- **WHEN** a visitor opens `/guide/bot`
- **THEN** every step shows, and the token step has a Log in button

## MODIFIED Requirements

### Requirement: CLI-38 Guide to run a bot
Anyone SHALL see at `/guide` a choice of plan: a bot or a site. `/guide/bot` (for anyone) and `/guide/site` (CLI-66) SHALL be setup flows (CLI-111) in both languages, with addresses and numbers from the public settings. Each library SHALL read its token from `BOT_TOKEN` and point at Dalan's Bot API, never `api.telegram.org`. The guides SHALL live only on these public pages; the dashboard links to them (CLI-110).

#### Scenario: Steps use the real addresses
- **GIVEN** the public settings say `bot_api_url` is `https://api.example.ir` and `site_url` is `https://example.ir`
- **WHEN** the flows are made in Persian and in English
- **THEN** the libraries name `https://api.example.ir`, the bot link starts with `https://example.ir/@`, and the talk step says the expiry

#### Scenario: Every library points at Dalan
- **WHEN** the library code is made for `https://api.example.ir`
- **THEN** there are seven libraries (python-telegram-bot, aiogram, pyTelegramBotAPI, Telegraf, grammY, node-telegram-bot-api, Telegram.Bot), each has `https://api.example.ir` and `BOT_TOKEN`, and none has `api.telegram.org`

#### Scenario: Site guide
- **GIVEN** the public settings say `site_url` is `https://example.ir`
- **WHEN** the site flow is made for Linux, Raspberry Pi or macOS, and for Windows
- **THEN** the install is `curl -fsSL https://example.ir/install.sh | sh` and `irm https://example.ir/install.ps1 | iex`; the run is `dalan http 3000 --name mysite`; keep it online is `dalan service install`

#### Scenario: Which screen
- **WHEN** the address is `/guide`, `/guide/bot` or `/guide/site`, for a visitor or a logged-in user
- **THEN** both get the plan choice, the bot guide and the site guide

#### Scenario: The bot's page fills in the new token
- **GIVEN** the bot's page shows a new token
- **WHEN** the builder reads the token card
- **THEN** it links to `/guide/bot`, whose token step puts a token in `BOT_TOKEN` behind dots until the eye

### Requirement: CLI-64 The guides are steppers
The login guide (`/guide/login`, CLI-97) SHALL show its steps as a stepper: the step to do now is open with "Back" and "Next"; a step already done is green, says "Done" and is closed, with a button to open it. A step the server cannot know SHALL be done only by "Next". The bot and site guides are setup flows (CLI-111), not steppers.

#### Scenario: First not done
- **GIVEN** a person on the login guide
- **WHEN** it opens
- **THEN** step 1 is open, and the others are not done

#### Scenario: Old user
- **GIVEN** the person pressed "Next" on step 1
- **WHEN** the stepper draws again
- **THEN** step 1 is green and says "Done", and step 2 is open

#### Scenario: Where the state comes from
- **GIVEN** the login guide opens
- **WHEN** it decides which steps are done
- **THEN** only "Next" makes a step done; the bot and site guides have no stepper

### Requirement: CLI-102 The guides on a computer
On a screen 960px or wider, the login guide's stepper SHALL use the width of the page: the step names SHALL be a list at the start side, and the open step SHALL be one big card beside it, with its title on top. One step SHALL always be open there. On a narrower screen the steps SHALL stay cards one under another (CLI-64), as wide as the page.

#### Scenario: The guide on a computer
- **GIVEN** a window 1440px wide
- **WHEN** the login guide opens
- **THEN** the step names are at the start side, the open step is a card more than 600px wide beside them, and together they fill the page width

#### Scenario: The guide on a phone
- **GIVEN** a phone
- **WHEN** the login guide opens
- **THEN** the steps are cards one under another, as wide as the page, with no sideways scroll

## REMOVED Requirements

### Requirement: CLI-65 The key step opens a modal
**Reason**: The site guide is a setup flow now (CLI-111): "Make a key" makes the key on the page and shows the login command in its step, behind dots until the eye.
**Migration**: None; the key and the command are in step 2 of `/guide/site`.
