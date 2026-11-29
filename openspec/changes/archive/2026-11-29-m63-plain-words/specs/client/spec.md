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
- **THEN** the hero has exactly one button, "Try it (free)", and the strip of names follows the hero

#### Scenario: Which screen
- **WHEN** the address is `/`, `/bots`, `/privacy`, `/faq`, `/showcase` or `/@bot`, for a visitor and for a logged-in user
- **THEN** a visitor gets landing, login, privacy, FAQ, showcase and login; a logged-in user gets landing, the bot list, privacy, FAQ, showcase and the chat

## ADDED Requirements

### Requirement: CLI-126 Plain words for beginners
The texts a beginner reads (landing, about, FAQ, plans, what you get, security list, guide steps, empty states of My bots and My apps, the Login with Dalan switch) SHALL use plain words in Persian and English and SHALL NOT explain how Dalan works inside (no "long polling", "getUpdates", "relay", "tunnel", "public IP", "proxy", "agent" and the like). The developer pages (`/llms.txt`, Bot API reference, code samples, the AI prompt) keep their exact words.

#### Scenario: Landing and empty states
- **WHEN** the beginner texts are read in Persian or English
- **THEN** none says "long polling", "getUpdates", "relay", "tunnel", "public IP", "connects out", "outgoing", "proxy", "hash", "rate limit", "proof of work", "Web Push", "subdomain" or "agent"; they say "no server to buy and no modem setup" instead

#### Scenario: Bots and sites
- **WHEN** the hero, the closing call, the page description and the app manifest are read
- **THEN** they name both bots and sites, not bots alone
