## MODIFIED Requirements

### Requirement: CLI-26 Landing page
A visitor and a logged-in user SHALL see at `/` a landing page in the current theme (CLI-35) that says only what Dalan does, its features and its plans, in this order: a hero with one call; a strip of names; the products (`#plans`): bots and sites, each a card with its traffic picture (CLI-109), then the console part (CLI-201); "Try it now" (`#try`); what you get (CLI-37); the three messages of DESIGN section 13; a security list; a closing call; a footer. It SHALL NOT show install steps other than the one line of "Try it now", or say "tunnel".

#### Scenario: Three messages in order
- **WHEN** the landing texts are read in Persian or English
- **THEN** they are, in this order: run your app from your own computer; real users verified by email or SMS without building a login; keeps working when outside links are down (Persian: when international internet is cut). None says "tunnel"

#### Scenario: Diagram parts
- **WHEN** the bot card picture is read in Persian or English
- **THEN** it goes from the users through Dalan to your computer, in plain words (CLI-126)

#### Scenario: A Telegram bot moves with no code change
- **WHEN** the bot card is read in Persian or English
- **THEN** it says Dalan bots work like Telegram bots, and a Telegram bot moves with no code change, only its server address pointed to Dalan

#### Scenario: Each plan opens its guide
- **WHEN** the products are read in Persian or English
- **THEN** there are three in this order, all built: bots, sites and the console, and they open `/guide/bot`, `/guide/site` and `/console`
- **AND** only bots and sites have a card with a traffic picture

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
- **WHEN** the address is `/`, `/console`, `/bots`, `/privacy`, `/faq`, `/showcase` or `/@bot`, for a visitor and for a logged-in user
- **THEN** a visitor gets landing, the console page, login, privacy, FAQ, showcase and login; a logged-in user gets landing, the console page, the bot list, privacy, FAQ, showcase and the chat

### Requirement: CLI-104 A colour per card
Each plan and each "What you get" card SHALL have its own colour (`--tone`): its icon badge, its small label and, on a product with a traffic picture, that picture. On hover a plan card SHALL take a soft tint of its colour and its button SHALL turn light. In each "What you get" and "Why Dalan" card the icon badge and the title SHALL share one line, the title in the middle of the badge's height.

#### Scenario: Colours per card
- **WHEN** the home page opens
- **THEN** the badges of the two product cards have two different colours, and the four "What you get" badges four different colours

#### Scenario: Hover
- **WHEN** the pointer is over a plan card
- **THEN** the card is tinted with its colour and its "Get started" button is light

#### Scenario: Title next to the icon
- **WHEN** the home page opens
- **THEN** in each "What you get" and "Why Dalan" card the title stands on the same line as the icon badge, next to it

### Requirement: CLI-109 A plan card is one link
Each product card on the home page SHALL be one link: bots and sites, each to its guide. The cursor SHALL be a hand over all of the card, and a click anywhere on it SHALL do what its button does.

#### Scenario: A click on the picture
- **WHEN** the visitor clicks the picture in the middle of the Sites card
- **THEN** the site guide (`/guide/site`) opens

#### Scenario: The console card
- **WHEN** the products section is read
- **THEN** the console has no such card; its part has one button to `/console` (CLI-201)

### Requirement: CLI-126 Plain words for beginners
The texts a beginner reads (landing, about, FAQ, plans, what you get, security list, guide steps, empty states of My bots and My apps, the Login with Dalan switch) SHALL use plain words in Persian and English and SHALL NOT explain how Dalan works inside (no "long polling", "getUpdates", "relay", "tunnel", "public IP", "proxy", "agent" and the like). The developer pages (`/llms.txt`, Bot API reference, code samples, the AI prompt) keep their exact words.

#### Scenario: Landing and empty states
- **WHEN** the beginner texts are read in Persian or English
- **THEN** none says "long polling", "getUpdates", "relay", "tunnel", "public IP", "connects out", "outgoing", "proxy", "hash", "rate limit", "proof of work", "Web Push", "subdomain" or "agent"; they say "no server to buy and no modem setup" instead

#### Scenario: Bots and sites
- **WHEN** the hero, the closing call, the page description and the app manifest are read
- **THEN** they name both bots and sites, not bots alone, and do not name the console: a new visitor learns Dalan step by step

### Requirement: CLI-136 A short hero and a free start
The hero SHALL have only a two-line title naming bots and sites, not the console (CLI-126), and one short line saying Dalan is free (owner, 2026-11-29). Its call and the closing call SHALL say "Get started (free)" («شروع کنید (رایگان)») to everyone, logged in or not, and go to `#plans`, never to the chats. The plans section and its menu link SHALL be labelled "Our products" («محصولات ما»).

#### Scenario: Logged in
- **GIVEN** a logged-in user
- **WHEN** the landing page is drawn in Persian or English
- **THEN** the hero button says "Get started (free)", not "Chats", and pressing it goes to `/#plans`

#### Scenario: Few words
- **WHEN** the hero is read in Persian or English
- **THEN** its title has at most seven words and its short line says "free"

### Requirement: CLI-201 The console on the home page
The home page SHALL show Dalan Console once, as the third product: a part inside the products section (`#plans`), right after the cards of bots and sites, with a title, at most three short points, one product picture (CLI-198) in the page's language and theme, and one button to `/console`. The picture SHALL load only when it comes near the screen.

#### Scenario: The part
- **WHEN** the home page is drawn in Persian or English
- **THEN** the part is the last one in the products section, has at most three points and one button, and the button opens `/console`
- **AND** nothing else in the page's body opens `/console`

#### Scenario: Theme and language
- **WHEN** the visitor changes the theme or the language
- **THEN** the picture changes to the one of that theme and language, and the page does not move
