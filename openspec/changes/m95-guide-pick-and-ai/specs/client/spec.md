## ADDED Requirements

### Requirement: CLI-147 The guides pick or make a bot or a site
Step 2 of the bot guide and step 3 of the site guide SHALL show a builder with bots (sites) one list of them (icon, name, `@username` or address, online light) with a last row "New bot" ("New app"), none chosen. A builder with none SHALL see the form at once (CLI-146 name for a site). "New bot" SHALL open the create form; the made bot joins the list, chosen. A chosen bot SHALL get "Replace token" (CLI-144). `?bot=<username>` or `?site=<name>` SHALL choose that bot or site when the page opens. A press in the guide SHALL never move the page: the step pressed in stays where it was on the screen, and no list has a "Choose…" item (owner, 2026-12-01).

#### Scenario: The list first
- **GIVEN** a builder with the bot `mofidbot`
- **WHEN** `/guide/bot` opens
- **THEN** step 2 lists `@mofidbot` and "New bot", none chosen, with no form and no "Replace token"

#### Scenario: A new bot from the list
- **GIVEN** a builder with the bot `mofidbot`
- **WHEN** they press "New bot", fill `weather_bot` and "Weather" and press "Create bot"
- **THEN** the list has `@weather_bot` chosen and its token shows as dots

#### Scenario: The page stays still
- **GIVEN** a builder with the bot `mofidbot`, with step 2 in the middle of the screen
- **WHEN** they press `@mofidbot`, then "New bot", then `@mofidbot` again
- **THEN** the row of `@mofidbot` stays at the same place on the screen each time

#### Scenario: Chosen by the address
- **WHEN** a builder with `mofidbot` and the site `mysite` opens `/guide/bot?bot=mofidbot` and `/guide/site?site=mysite`
- **THEN** `@mofidbot` and `mysite` are chosen, and their waiting boxes follow them

### Requirement: CLI-148 A token or key fills every command after it
Once the bot guide has a token, every later command that needs it SHALL hold it, as dots until the eye: the token line and the "Keep it running" file, whose start line SHALL follow the chosen library. Without a token they SHALL say `<token>`. A token shown on a bot's page (CLI-49) SHALL reach the guide opened from that page for that bot only, kept in memory, never in the address or in storage.

#### Scenario: The keep-running file
- **GIVEN** a builder picks grammY and makes the bot `weather_bot`
- **WHEN** step 5 shows
- **THEN** the file has `BOT_TOKEN=` with the token as dots until the eye, and `ExecStart=/usr/bin/env node bot.mjs`

#### Scenario: From the bot's page
- **GIVEN** a builder made a new token on `/bots/mofidbot`
- **WHEN** they press "Step by step" on that page
- **THEN** `/guide/bot?bot=mofidbot` opens with `@mofidbot` chosen and its token in step 2, with no "Replace token"

### Requirement: CLI-149 Build with AI in the guides
`/guide/bot` and `/guide/site` SHALL have a switch above the steps, "Step by step" and "With AI"; With AI SHALL be kept in the address as `?mode=ai`. With AI SHALL show three steps: pick or make the bot or site (CLI-147); the token line (the key line, `DALAN_KEY`, for a site) and a ready prompt for it with Copy; the waiting box. The prompt SHALL name the bot or the site's address, the site and Bot API addresses (ADM-15) and `/llms.txt`, and SHALL say the token is in `BOT_TOKEN` (the key in `DALAN_KEY`); it SHALL never hold a token or a key (CLI-30). The made token, key and choice SHALL stay when the switch changes.

#### Scenario: The bot prompt
- **GIVEN** a builder with the bot `mofidbot`
- **WHEN** they open `/guide/bot?mode=ai`, choose `@mofidbot` and replace its token
- **THEN** three steps show; step 2 has the token line as dots and a prompt with `@mofidbot`, `BOT_TOKEN`, `/llms.txt` and the Bot API address, and no token

#### Scenario: The site prompt
- **WHEN** a builder opens `/guide/site?mode=ai`, chooses `mysite` and makes a key
- **THEN** step 2 has `DALAN_KEY` with the key as dots and a prompt with `--name mysite` and `DALAN_KEY`, and no key

#### Scenario: The switch keeps the work
- **GIVEN** a builder made `weather_bot` in "Step by step"
- **WHEN** they press "With AI"
- **THEN** the address has `?mode=ai`, `@weather_bot` is still chosen and its token line still shows

### Requirement: CLI-150 Build with AI from the dashboard
My bots and My apps SHALL have "With AI" beside "New …" in the title row and in the empty state; it opens the guide with `?mode=ai`. A bot's page and an app's page SHALL have a "Run it" card with "Step by step" and "With AI", which open the guide with that bot (`?bot=`) or app (`?site=`) chosen. These pages SHALL show no prompt and no setup steps (CLI-110).

#### Scenario: My bots
- **WHEN** a builder presses "With AI" on My bots
- **THEN** `/guide/bot?mode=ai` opens

#### Scenario: An app's page
- **WHEN** a builder presses "With AI" on `/dashboard/apps/mysite`
- **THEN** `/guide/site?site=mysite&mode=ai` opens with `mysite` chosen

## MODIFIED Requirements

### Requirement: CLI-63 Back to where the person came from
After a login the client SHALL show the address the person came from (`next`), taken from `?next=` or from `sessionStorage` key `dalan.next`, which the client SHALL keep before it leaves for GitHub and clear after use. Only an internal path SHALL be accepted. With no accepted address, a login from `/` SHALL go to "My bots" (`/bots`), and a login from any other address SHALL stay on it; on a guide (`/guide/...`) with its query (CLI-149).

#### Scenario: Internal path
- **GIVEN** `next` is `/guide/site`
- **WHEN** the login ends
- **THEN** the screen is `/guide/site`

#### Scenario: Foreign address
- **GIVEN** `next` is `//evil.example` or `https://evil.example` or `/\evil.example`
- **WHEN** the login ends
- **THEN** the address is ignored and the person goes to `/bots`

#### Scenario: What an internal path is
- **GIVEN** `next` does not start with exactly one `/`, or starts with `//` or `/\`, or has a `\` or a control character, or is longer than 200 characters, or is `javascript:x`
- **WHEN** the login ends
- **THEN** the address is ignored

#### Scenario: GitHub round trip
- **GIVEN** the person pressed "Log in with GitHub" on `/guide/site`
- **WHEN** GitHub sends them back to `/`
- **THEN** after the login the screen is `/guide/site` and `dalan.next` is empty

#### Scenario: No address
- **GIVEN** the person logs in from `/` with no `next`
- **WHEN** the login ends
- **THEN** the screen is `/bots`

#### Scenario: A guide with its query
- **GIVEN** a visitor on `/guide/bot?mode=ai` presses Log in
- **WHEN** the login ends
- **THEN** the screen is `/guide/bot?mode=ai`

### Requirement: CLI-110 Dashboard lists: New, Documentation and the empty state
My bots, My apps and Access keys SHALL have a primary "New …" button and a "Documentation" menu of this site's public guides (owner, 2026-11-28, after ngrok); My bots and My apps also "With AI" (CLI-150). An empty list SHALL be one empty state: icon, title, one paragraph, then the same buttons. No dashboard page SHALL show setup steps or code samples, only the item's own values.

#### Scenario: Empty lists
- **GIVEN** a builder with no bot, no site and no key
- **WHEN** My bots, My apps and Access keys open, in Persian and in English
- **THEN** each shows the empty state with its icon, title, paragraph, "New …" and Documentation, and no guide

#### Scenario: Lists with items
- **GIVEN** a builder with one bot, one site and one key
- **WHEN** the same pages open
- **THEN** each shows its list with "New …" and Documentation, and no empty state

#### Scenario: Documentation
- **WHEN** Documentation is pressed on My bots
- **THEN** a menu opens with `/guide/bot` and `/llms.txt`; a link, a click outside or Escape closes it

#### Scenario: Both languages and a phone
- **WHEN** an empty state is drawn in Persian and in English, on a computer and at 360px
- **THEN** it starts at the language's side (CLI-101), the icon sits on a soft brand square, and nothing scrolls sideways

#### Scenario: A bot's page
- **WHEN** a builder opens `/bots/mofidbot`
- **THEN** there are no tabs, steps or code samples, and the title row has Documentation

### Requirement: CLI-140 An app's own page
`/dashboard/apps/<name>` SHALL be the page of the builder's app `<name>`, with Back to My apps and four cards: the app (address link, online or offline refreshed every 10 seconds, `dalan http 3000 --name <name>` with Copy), "Run it" (CLI-150), Login with Dalan for this app only (CLI-97, CLI-139), and Delete. A name that is not the builder's app SHALL say so, with a way back. A non-builder sees My apps (CLI-23).

#### Scenario: Open an app
- **GIVEN** the builder's app `shop` is online
- **WHEN** they open `/dashboard/apps/shop`
- **THEN** the page shows `shop`, its address, "Online", the start command with Copy, "Run it", and the Login with Dalan switches of `shop` only

#### Scenario: Delete
- **WHEN** the builder presses Delete on `shop` and confirms
- **THEN** the site is deleted, a toast says so, and My apps opens without `shop`

#### Scenario: Not an app of theirs
- **WHEN** a builder opens `/dashboard/apps/other`
- **THEN** the page says the app is not in their apps, with a button back to My apps

### Requirement: CLI-144 The bot guide never stops a bot by surprise
In step 2 of `/guide/bot`, a builder SHALL make a new bot on the page and see its first token there, with no change to any other bot. While the bot list loads, step 2 SHALL show no button. The guide SHALL never choose an existing bot by itself (only `?bot=`, CLI-147, chooses one for them); only a bot the builder chooses SHALL show in steps 3 and 4 and get a red "Replace token" button, whose question names the bot.

#### Scenario: The list is still loading
- **GIVEN** a builder whose bot list has not come yet
- **WHEN** `/guide/bot` opens
- **THEN** step 2 says it is loading and has no button

#### Scenario: A new bot
- **GIVEN** a builder who has the bot `mofidbot`
- **WHEN** they open `/guide/bot`, press "New bot", type `weather_bot` and "Weather" and press "Create bot"
- **THEN** the token of `weather_bot` shows as dots, step 4 shows `/@weather_bot`, and no token of `mofidbot` is replaced

#### Scenario: An existing bot only by choice
- **GIVEN** a builder who has the bot `mofidbot`
- **WHEN** `/guide/bot` opens
- **THEN** no bot is chosen, step 2 has no "Replace token" button, and step 4 shows `/@your_bot`
- **WHEN** they choose `@mofidbot` in the list, then "Replace token"
- **THEN** the question names `@mofidbot`, and only after yes is its token replaced

### Requirement: CLI-146 The site guide makes or picks a site
Step 3 of `/guide/site` SHALL show the list of CLI-147. A builder with no site gets an app name field with a name from the username; "New app" gives an empty field. The run command, the waiting box and the traffic table SHALL follow only the chosen site or the name in the field; a name that breaks SITE-02 SHALL show as `<name>`. A new name needs no step on the page: the agent's first run claims it (SITE-03).

#### Scenario: No site yet
- **GIVEN** a builder `test` with no site
- **WHEN** `/guide/site` opens
- **THEN** the field holds `test` and step 3 shows `dalan http 3000 --name test`

#### Scenario: A new app next to an old one
- **GIVEN** a builder whose site `mysite` is online
- **WHEN** `/guide/site` opens, they press "New app" and type `shop` in the field
- **THEN** `mysite` is not chosen, step 3 shows `dalan http 3000 --name shop`, and the waiting box still waits

#### Scenario: An old site by choice
- **GIVEN** a builder whose site `mysite` is online
- **WHEN** they choose `mysite` in the list
- **THEN** step 3 shows `--name mysite` and the waiting box shows it online

#### Scenario: A bad name
- **WHEN** a builder types `a_b` in the field
- **THEN** step 3 shows `dalan http 3000 --name <name>`
