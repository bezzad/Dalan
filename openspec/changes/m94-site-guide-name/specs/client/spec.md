## ADDED Requirements

### Requirement: CLI-146 The site guide makes or picks a site
Step 3 of `/guide/site` SHALL have an app name field. For a builder with no site it SHALL hold a name made from their username. For a builder with sites it SHALL start empty, with a list of their sites where none is chosen; choosing one SHALL put its name in the field. The run command, the waiting box and the traffic table SHALL follow only the name in the field; a name that breaks SITE-02 SHALL show as `<name>` in the command. A new name SHALL need no step on the page: the agent's first run claims it (SITE-03).

#### Scenario: No site yet
- **GIVEN** a builder `test` with no site
- **WHEN** `/guide/site` opens
- **THEN** the field holds `test` and step 3 shows `dalan http 3000 --name test`

#### Scenario: A new app next to an old one
- **GIVEN** a builder whose site `mysite` is online
- **WHEN** `/guide/site` opens and they type `shop` in the field
- **THEN** no site is chosen in the list, step 3 shows `dalan http 3000 --name shop`, and the waiting box still waits

#### Scenario: An old site by choice
- **GIVEN** a builder whose site `mysite` is online
- **WHEN** they choose `mysite` in the list
- **THEN** the field holds `mysite`, step 3 shows `--name mysite` and the waiting box shows it online

#### Scenario: A bad name
- **WHEN** a builder types `a_b` in the field
- **THEN** step 3 shows `dalan http 3000 --name <name>`

## MODIFIED Requirements

### Requirement: CLI-111 The bot and site guides are setup flows
`/guide/site` and `/guide/bot` SHALL show every step at once, numbered down the start side (owner, 2026-11-28, after ngrok). Site: pick a device, make a key, name the app and run it with a live "waiting" box (CLI-146), keep it online, live traffic (SITE-27). Bot: pick a library, the token, run it with a live "waiting" box, the link, keep it running. A key or token SHALL show as dots until the eye is pressed.

#### Scenario: Site flow
- **GIVEN** a builder with no site online
- **WHEN** `/guide/site` opens in Persian or in English
- **THEN** five numbered steps show; Docker gives `docker build -t dalan <site>/agent.Dockerfile`; "Make a key" shows `dalan login` with dots until the eye; step 3 says it waits; the traffic table says requests show up here

#### Scenario: The app comes online
- **GIVEN** the builder's site `mysite` is online and has a request
- **WHEN** the site flow is open and they choose `mysite` in step 3 (CLI-146)
- **THEN** the waiting box shows `mysite` with its address, and the table shows the request's path and client address

#### Scenario: Bot flow
- **WHEN** a builder with the online bot `mofidbot` picks grammY in `/guide/bot` and chooses `@mofidbot` in step 2 (CLI-144)
- **THEN** the install line is `npm install grammy`, the code points at Dalan's Bot API, the run line is `node bot.mjs`, and the waiting box shows `@mofidbot` online

#### Scenario: A visitor
- **WHEN** a visitor opens `/guide/bot`
- **THEN** every step shows, and the token step has a Log in button
