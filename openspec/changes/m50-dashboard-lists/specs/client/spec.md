## ADDED Requirements

### Requirement: CLI-109 Dashboard lists: New, Documentation and the empty state
My bots, My apps and Access keys SHALL have a primary "New …" button and a "Documentation" menu of this site's public guides (owner, 2026-11-28, after ngrok). An empty list SHALL be one empty state: icon, title, one paragraph, "New …" and Documentation. No dashboard page SHALL show setup steps or code samples, only the item's own values.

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

## MODIFIED Requirements

### Requirement: CLI-24 My bots
`/bots` SHALL list the builder's bots: icon (CLI-50), name, `@username`, online or last seen, a suspended mark; a tap opens `/bots/<username>` (CLI-49). With none, the empty state of CLI-109 with "New bot" and Documentation. With bots, the title row SHALL have "New bot", opening `/bots/new`, and Documentation (username, name, optional icon); after it the client SHALL open the new bot's page with its token shown (CLI-49). The chat list SHALL have a "Create a bot" button for every user that opens `/bots`.

#### Scenario: List
- **GIVEN** a builder with bots `a_bot` (online) and `b_bot` (last seen yesterday)
- **WHEN** `/bots` is shown
- **THEN** there are two rows with icon or letter, name, username and status, and no token or guide on this page

#### Scenario: Empty
- **WHEN** a builder with no bots opens `/bots`
- **THEN** the page shows the empty state with "New bot" and Documentation, and no list

#### Scenario: Create
- **WHEN** the builder creates `weather_bot` on `/bots/new` with an icon
- **THEN** the address becomes `/bots/weather_bot`, the token is shown once with Copy, and the bot has the icon

#### Scenario: Token shown once
- **WHEN** a builder creates a bot
- **THEN** the token is shown with the copy button on the bot's page, and after closing it or loading the page again the page shows the bot without the token

### Requirement: CLI-30 Access keys and ready prompt
For an approved builder or an admin, the account SHALL have a part for AI assistants (`#keys`): the keys (name, made, expires) with delete, "New key" that opens a form that makes a key and shows it once with Copy, Documentation (CLI-109), and a ready prompt to copy. With no key, the keys card SHALL be the empty state of CLI-109. "My bots" and "My apps" SHALL NOT show it or link to it: Access keys is in the dashboard side menu (owner, 2026-11-28). The prompt SHALL name the site and Bot API addresses from the public settings (ADM-15), `/llms.txt`, the MCP door and the CLI, and SHALL never hold a key.

#### Scenario: Ready prompt
- **GIVEN** the public settings say site `https://dalanet.ir` and Bot API `https://api.dalanet.ir`
- **WHEN** the ready prompt is made in Persian and in English
- **THEN** it has `https://dalanet.ir/llms.txt`, `https://dalanet.ir/api/mcp`, `https://dalanet.ir/dalan.mjs` and `https://api.dalanet.ir`

#### Scenario: In the account
- **GIVEN** an approved builder
- **WHEN** the account screen opens
- **THEN** it shows the AI assistants part with the keys, "New key", Documentation and the ready prompt; the form opens only on "New key"

#### Scenario: Not a builder
- **GIVEN** a user who is not an approved builder or an admin
- **WHEN** the account screen opens
- **THEN** there is no AI assistants part

#### Scenario: My bots
- **WHEN** an approved builder opens "My bots"
- **THEN** it shows only the bots: no keys, form, prompt or link to Access keys

### Requirement: CLI-38 Guide to run a bot
Anyone SHALL see at `/guide` a choice of plan: a bot or a site. In both languages, `/guide/bot` SHALL show nine steps to run a bot without an AI agent and `/guide/site` five steps (CLI-39), with addresses and numbers from the public settings. The token test SHALL show where the whole token goes. The guides SHALL live only on these public pages; the dashboard links to them (CLI-109).

#### Scenario: Steps use the real addresses
- **GIVEN** the public settings say `bot_api_url` is `https://api.example.ir`, `site_url` is `https://example.ir` and the expiry is 60 seconds
- **WHEN** the guide is made in Persian and in English
- **THEN** both have nine steps; the token test is `curl https://api.example.ir/bot12:AbCdEfGhIjKlMnOp/getMe` and its text names `bot`; the run step shows `https://example.ir/@`; the last step says 60 seconds

#### Scenario: Every library points at Dalan
- **WHEN** the library code is made for `https://api.example.ir`
- **THEN** there are seven samples (python-telegram-bot, aiogram, pyTelegramBotAPI, Telegraf, grammY, node-telegram-bot-api, Telegram.Bot), each has `https://api.example.ir` and none has `api.telegram.org`

#### Scenario: Site guide
- **GIVEN** the public settings say `site_url` is `https://example.ir`
- **WHEN** the site guide is made in Persian and in English
- **THEN** both have five steps; the install step has `curl -fsSL https://example.ir/install.sh | sh` and `irm https://example.ir/install.ps1 | iex`; the try step has `dalan http 3000 --name mysite` and says Ctrl+C stops it; the last step has `dalan service install`

#### Scenario: Which screen
- **WHEN** the address is `/guide`, `/guide/bot` or `/guide/site`, for a visitor or a logged-in user
- **THEN** both get the plan choice, the bot guide and the site guide

#### Scenario: The bot's page fills in the new token
- **GIVEN** the bot's page shows the new token `7:XyZ`
- **WHEN** its run steps are made
- **THEN** they are numbered from 1, the first is the token test `curl https://api.example.ir/bot7:XyZ/getMe`, and with no token shown it is the sample again

### Requirement: CLI-39 My apps
"My apps" (`/apps`) SHALL list a builder's sites (name, address link, online or offline), delete asks first, refreshed every 10 seconds. With sites, the title row SHALL have "New app" and Documentation (CLI-109); with none, the empty state of CLI-109. "New app" SHALL open a form: the site name and the app's port; Create reserves the name (SITE-24) or says why it cannot, then shows the one command `dalan http <port> --name <name>` for it with Copy, until Close. The setup steps (install the agent, log in, keep it online) SHALL be only in the public site guide (CLI-38). Each action ends in a toast; a non-builder sees how to become one.

#### Scenario: Reserve
- **WHEN** a builder presses "New app", gives the name `mysite` and port `3000`, and presses Create
- **THEN** the name appears in the list, a toast says so, and the form shows `dalan http 3000 --name mysite`; a taken name shows its error

#### Scenario: Guide commands
- **WHEN** a builder opens "My apps"
- **THEN** there is no install line, login command or `dalan service install` on the page

#### Scenario: Not a builder
- **WHEN** a user who is not a builder opens "My apps"
- **THEN** they see the way to become a builder, and no site list

### Requirement: CLI-49 A bot's own page
`/bots/<username>` SHALL show one of the builder's bots: icon (CLI-50), name with rename, status, its link `<site_url>/@<username>` with Open and Copy, New token and Delete (both ask first), the showcase part (CLI-29), and Documentation in the title row (CLI-109). It SHALL NOT show a run guide, code samples or setup steps: a bot that exists is already made; the public bot guide has the steps. Every value SHALL be this bot's. The token SHALL show only right after create or New token, until Close or leaving, with one line that links to the bot guide. Another username SHALL show "bot not found" with a link to `/bots`.

#### Scenario: Only this bot
- **GIVEN** the builder has bots 4 `mofidbot` and 9 `other_bot`, and just made a new token for `other_bot`
- **WHEN** the builder opens `/bots/mofidbot`
- **THEN** every link and value names `mofidbot`, no token is shown, and there is no run guide

#### Scenario: Link
- **WHEN** the builder taps Copy at the link
- **THEN** `https://dalanet.ir/@mofidbot` is copied and a toast says so

#### Scenario: Unknown bot
- **WHEN** the builder opens `/bots/nobody_bot`
- **THEN** the page says the bot was not found and links to `/bots`

