## MODIFIED Requirements

### Requirement: CLI-26 Landing page
A visitor and a logged-in user SHALL see at `/` a landing page in the current theme (CLI-35) that says only what Dalan does, its features and its plans, in this order: a hero with one call; a strip of names; the plans (`#plans`), each with "Get started" to its guide (CLI-38); "Try it now" (`#try`); what you get (CLI-37); the three messages of DESIGN section 13; a security list; a closing call; a footer. It SHALL NOT show install steps other than the one line of "Try it now", or say "tunnel".

#### Scenario: Three messages in order
- **WHEN** the landing texts are read in Persian or English
- **THEN** they are, in this order: run your app from your own computer; real users verified by email or SMS without building a login; keeps working when outside links are down (Persian: when international internet is cut). None says "tunnel"

#### Scenario: Diagram parts
- **WHEN** the bot card picture is read in Persian or English
- **THEN** it goes from the users through Dalan to your computer, in plain words (CLI-126)

#### Scenario: Each plan opens its guide
- **WHEN** the plans are read in Persian or English
- **THEN** there are two, bots and sites, both built, and their guides are `/guide/bot` and `/guide/site`

#### Scenario: No install steps
- **WHEN** the landing page is drawn
- **THEN** it has no code block and no steps; the only command is the install line of "Try it now"

#### Scenario: Try it now
- **GIVEN** the public settings say the site is `https://dalanet.ir`
- **WHEN** the landing page is drawn in Persian or English
- **THEN** "Try it now" shows `curl -fsSL https://dalanet.ir/install.sh | sh`, Windows shows `irm https://dalanet.ir/install.ps1 | iex`, and it links `/guide/site` and `/guide/bot`

#### Scenario: One call in the hero
- **WHEN** the landing page is drawn in Persian or English
- **THEN** the hero has exactly one button, "Get started (free)", and the strip of names follows the hero

#### Scenario: Which screen
- **WHEN** the address is `/`, `/bots`, `/privacy`, `/faq`, `/showcase` or `/@bot`, for a visitor and for a logged-in user
- **THEN** a visitor gets landing, login, privacy, FAQ, showcase and login; a logged-in user gets landing, the bot list, privacy, FAQ, showcase and the chat

## ADDED Requirements

### Requirement: CLI-131 A short hero and a free start
The hero SHALL say only a two-line title that names both bots and sites (CLI-126) and one short line that says Dalan is free, no server and no modem setup (owner, 2026-11-29, like ngrok's "Connect anything, anywhere."). Its one call and the closing call SHALL be "Get started (free)" (Persian «شروع کنید (رایگان)») for a visitor and for a logged-in user alike, and SHALL go to the plans (`#plans`), whose cards open each guide (CLI-38); never to the chats. The plans section and its menu link SHALL be labelled "Our products" («محصولات ما»).

#### Scenario: Logged in
- **GIVEN** a logged-in user
- **WHEN** the landing page is drawn in Persian or English
- **THEN** the hero button says "Get started (free)", not "Chats", and pressing it goes to `/#plans`

#### Scenario: Few words
- **WHEN** the hero is read in Persian or English
- **THEN** its title has at most seven words and its short line says "free"

### Requirement: CLI-132 Logos in the strip
Each name in the strip of names (CLI-105) SHALL have its logo before it, drawn in the page in one colour (rule 7: nothing from another host). The strip SHALL name the apps people write bots for (Telegram, WhatsApp, Discord, Signal, Viber, Messenger), GitHub, ChatGPT and Claude, besides languages and frameworks.

#### Scenario: Every name has a logo
- **WHEN** the landing page is drawn
- **THEN** every name of the strip has an inline SVG logo, and the names include Telegram, WhatsApp, GitHub, ChatGPT and Claude
