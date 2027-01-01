## MODIFIED Requirements

### Requirement: CLI-26 Landing page
A visitor and a logged-in user SHALL see at `/` a landing page in the current theme (CLI-35) that says only what Dalan does, its features and its plans, in this order: a hero with one call; a strip of names; the three products (`#plans`, CLI-109, CLI-201); "Try it now" (`#try`); what you get (CLI-37); the three messages of DESIGN section 13; a security list; a closing call; a footer. It SHALL NOT show install steps other than the one line of "Try it now", or say "tunnel".

#### Scenario: Three messages in order
- **WHEN** the landing texts are read in Persian or English
- **THEN** they are, in this order: run your app from your own computer; real users verified by email or SMS without building a login; keeps working when outside links are down (Persian: when international internet is cut). None says "tunnel"

#### Scenario: Diagram parts
- **WHEN** the pictures of the bot and site cards are read in Persian or English
- **THEN** each says its story in one text alternative, from the users through Dalan to your own computer and back, and shows no written feature points (CLI-107)

#### Scenario: A Telegram bot moves with no code change
- **WHEN** the bot card is read in Persian or English
- **THEN** it says Dalan bots work like Telegram bots, and a Telegram bot moves with no code change, only its server address pointed to Dalan

#### Scenario: Each plan opens its guide
- **WHEN** the products are read in Persian or English
- **THEN** there are three in this order, all built: bots, sites and the console, and they open `/guide/bot`, `/guide/site` and `/console`
- **AND** only bots and sites have a card with a traffic picture; the console part follows them (CLI-201)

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

### Requirement: CLI-107 The traffic pictures show the way
Each of the bot and site cards SHALL have its own picture, in the card's colour, that tells its story without written feature points (owner, 2026-12-25). Dashes SHALL move toward their arrow; Persian SHALL mirror English. Each picture SHALL have one text alternative in the page language, keep its place while the page loads, fit its card from 320px on, and rest far outside the screen where the browser can. With `prefers-reduced-motion` nothing SHALL move.

#### Scenario: The two stories
- **WHEN** the home page is drawn
- **THEN** the bot picture shows a phone, the Dalan gate and the bot on the builder's computer, with a message going there and its reply coming back
- **AND** the site picture shows people around the globe, one fixed address (`mysite.<sites domain>`), a lock around the gate and the site on the builder's computer, with a request going there and the page coming back

#### Scenario: A picture per card, no written points
- **WHEN** the home page opens in English or in Persian
- **THEN** the two cards have two different pictures with no list; the bot picture has no words and the site picture only the address
- **AND** each picture has one text alternative in that language

#### Scenario: The way of the traffic
- **WHEN** the home page opens in English or in Persian
- **THEN** in each picture one line goes from the users through Dalan to the computer and one comes back, a request and a reply travel on them, and the Persian picture is the mirror of the English one

#### Scenario: Narrow phone
- **WHEN** the home page is 320px wide, in either language
- **THEN** no part of a picture is outside it, the address is at least 13px (14px in Persian), and the page does not scroll sideways

#### Scenario: Reduced motion
- **GIVEN** the system asks for reduced motion
- **WHEN** the home page opens
- **THEN** nothing in the pictures moves, and the request, the reply and the page are all visible

### Requirement: CLI-136 A short hero and a free start
The hero SHALL have only a two-line title naming bots and sites, not the console (CLI-126), and one short line saying Dalan is free (owner, 2026-11-29). Its call and the closing call SHALL say "Get started (free)" («شروع کنید (رایگان)») to everyone, logged in or not, and go to `#plans`, never to the chats. The plans section and its menu link SHALL be labelled "Our products" («محصولات ما»).

#### Scenario: Logged in
- **GIVEN** a logged-in user
- **WHEN** the landing page is drawn in Persian or English
- **THEN** the hero button says "Get started (free)", not "Chats", and pressing it goes to `/#plans`

#### Scenario: Few words
- **WHEN** the hero is read in Persian or English
- **THEN** its title has at most seven words (count the Persian expression “هر جا” as one unit) and its short line says "free"
- **AND** the highlighted line reads “آنلاین از هر جا” or “online from anywhere”

### Requirement: CLI-199 The product page of the console
`/console` SHALL be a public page for Dalan Console, with the site header and footer, for a visitor and a logged-in user. It SHALL have in this order: a title, a short lead and one button to `/guide/console`, over a big picture; the scroll story (CLI-204); a real case of Dalan and the console together; how it is kept safe; how to start, in at most four short steps; a closing call to `/guide/console`.

#### Scenario: The parts
- **WHEN** the page is drawn in Persian or English
- **THEN** its story has, in this order, orchestration with the choice of a model, providers and models, usage and continuity, threads of several projects, projects and history, general chat, the terminal, and Secure Connection, each with a picture in the page's language and theme

#### Scenario: The real case
- **WHEN** the case is read in Persian or English
- **THEN** a site or bot on the owner's computer breaks while the owner is away, and in four steps they find the cause, fix it, run the new version and check it from the phone, with the assistant or the terminal

#### Scenario: The way to the install
- **WHEN** a visitor reaches the end of the page
- **THEN** its button says "How to Install" or «نصب کنسول» and opens `/guide/console`

#### Scenario: One main call
- **WHEN** the page is drawn
- **THEN** its first screen has one primary button, which opens `/guide/console`

#### Scenario: On a phone
- **WHEN** the page is open at 320px, 390px and 740 by 360 in both languages
- **THEN** nothing scrolls sideways, and no picture moves the text when it loads

#### Scenario: Still
- **GIVEN** the system asks for reduced motion
- **WHEN** the page is open
- **THEN** nothing on it moves

#### Scenario: Only our own files
- **WHEN** the page has loaded with all its pictures
- **THEN** every request went to the site itself, and no picture of the other language or theme was asked for
