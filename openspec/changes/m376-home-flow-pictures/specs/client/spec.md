## MODIFIED Requirements

### Requirement: CLI-26 Landing page
A visitor and a logged-in user SHALL see at `/` a landing page in the current theme (CLI-35) that says only what Dalan does, its features and its plans, in this order: a hero with one call; a strip of names; the three products (`#plans`, CLI-109, CLI-201); "Try it now" (`#try`); what you get (CLI-37); the three messages of DESIGN section 13; a security list; a closing call; a footer. It SHALL NOT show install steps other than the one line of "Try it now", or say "tunnel".

#### Scenario: Three messages in order
- **WHEN** the landing texts are read in Persian or English
- **THEN** they are, in this order: run your app from your own computer; real users verified by email or SMS without building a login; keeps working when outside links are down (Persian: when international internet is cut). None says "tunnel"

#### Scenario: Diagram parts
- **WHEN** the pictures of the bot and site cards are read in Persian or English
- **THEN** each says its story in one text alternative, from the users through Dalan to your computer at home and back, and shows no written feature points (CLI-107)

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

### Requirement: CLI-42 Simple header and a phone menu
The site header SHALL link only to Our products, Console, Showcase and Guide, in this order; FAQ and Privacy SHALL be only in the footer. Below 760px the links SHALL fold into a round ☰ button after the header tools, which opens a panel with the same links; a link, a click outside or Escape SHALL close it. A tick icon in a list SHALL sit in the middle of the first text line. No page SHALL scroll sideways on a phone, in portrait or in landscape.

#### Scenario: Header and footer links
- **WHEN** a public page is drawn in Persian or English
- **THEN** the header links go to `/#plans`, `/console`, `/showcase` and `/guide`, none goes to `/faq` or `/privacy`, and the footer links go to both

#### Scenario: Phone menu
- **WHEN** the header is drawn and the ☰ button is pressed, then pressed again
- **THEN** the panel opens with the four links and `aria-expanded` is `true`, then it closes and `aria-expanded` is `false`

#### Scenario: Folded on a phone
- **WHEN** the style sheet is read
- **THEN** below 760px the header links are hidden and the ☰ button is shown; above it the ☰ button is hidden

#### Scenario: List icons line up
- **WHEN** a list with tick icons (what you get, security, the console part) is drawn in Persian or English, at any width
- **THEN** each icon sits in the middle of the first line of its text, by the line height of the font, never by a fixed offset

#### Scenario: No sideways scroll
- **WHEN** the landing, console, guide, showcase, FAQ, privacy, login, bot list and chat pages are open in a browser at 360 by 740 and at 740 by 360 pixels
- **THEN** no page is wider than the screen

#### Scenario: Header on top
- **WHEN** the style sheet is read
- **THEN** the header and its menus stay above the page, so a tap on them never reaches what scrolls under them: the site header's `z-index` is above every other `z-index` of the page (a whole-card link of a plan card, a box of a diagram), and only the floating layers (message menu, toasts, picture viewer) are above it

#### Scenario: Four links in one row
- **WHEN** a public page is open at 760px in Persian or English, for a visitor and for a logged-in user
- **THEN** the four links and the header tools stand in one row with no overlap, and the page does not scroll sideways

#### Scenario: Products in the footer
- **WHEN** a public page is drawn
- **THEN** the Product column of the footer has bots, sites and the console, and the console goes to `/console`

### Requirement: CLI-76 Readable small text on public pages
On public pages, no text other than code SHALL be smaller than `--text-small`: 13px in English, 14px in Persian. Section labels (`.label`: the line above a section title, product labels, footer column titles) SHALL use `--text-label`: 14px in English and 15px in Persian. Both sizes SHALL be tokens in `:root`, set again under `:lang(fa)`.

#### Scenario: Persian section label
- **WHEN** the landing page is shown in Persian
- **THEN** the label "امکانات" is 15px, in Vazirmatn, with no letter spacing

#### Scenario: English section label
- **WHEN** the landing page is shown in English
- **THEN** the section labels are 14px, uppercase

#### Scenario: Nothing below the floor
- **WHEN** the CSS rules used by public pages are read (code blocks aside)
- **THEN** no font size is below `--text-small`, and `.label` and `.soon` use the tokens

### Requirement: CLI-107 The traffic pictures show the way
The bot card and the site card SHALL each have a picture of their own, drawn in the page in the card's colour, that tells its story without written feature points (owner, 2026-12-25). Bots: a phone sends a message through the Dalan gate to the bot on the computer at home, and its reply comes back to the phone. Sites: people around the globe open one fixed address (`mysite.<sites domain>`, the only words in a picture), and the request goes through a lock around the Dalan gate to the computer at home and brings the page back. The dashes of each line SHALL move toward its arrow. The Persian picture SHALL be the mirror of the English one, with the address left to right. Each picture SHALL have one text alternative in the page language, keep its place while the page loads, fit its card from 320px on, and not animate far outside the screen where the browser can skip it. With `prefers-reduced-motion` nothing SHALL move and the whole picture SHALL show.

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
