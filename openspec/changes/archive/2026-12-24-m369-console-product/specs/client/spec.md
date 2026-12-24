## ADDED Requirements

### Requirement: CLI-198 Product pictures of the console
The pictures of Dalan Console on the site SHALL be taken from the real console and Dalan pages with made-up data, in CI, in both languages and both themes. `client/public/console-shots/shots.json` SHALL name each one with its size and alt text; each file SHALL be a local WebP of exactly that size. All together SHALL stay under 5 MB, and one under 200 KB. They SHALL show no real person, account, address or project.

#### Scenario: Files and list agree
- **WHEN** the client tests read the folder
- **THEN** each name in the list has its four files (`en`, `fa`, `light`, `dark`) with the size in the list, and there is no other picture

#### Scenario: Alt texts
- **WHEN** the alt texts are read
- **THEN** each picture has one in Persian and one in English, with no full stop, no "VPN" and no name of the country in English

#### Scenario: Taken again
- **WHEN** a pull request changes the console's page or the demo data
- **THEN** the `ui-test` workflow makes the pictures again by itself and gives them as the artifact `console-shots`

### Requirement: CLI-199 The product page of the console
`/console` SHALL be a public page for Dalan Console, with the site header and footer, for a visitor and a logged-in user. It SHALL have in this order: a title, a short lead and one button to `/guide/console`, over a big picture; the scroll story (CLI-204); a real case of Dalan and the console together; how it is kept safe; how to start, in at most four short steps; a closing call to `/guide/console`.

#### Scenario: The parts
- **WHEN** the page is drawn in Persian or English
- **THEN** its story has, in this order, orchestration with the choice of a model, providers and models, usage and continuity, threads of several projects, projects and history, general chat, the terminal, and Secure Connection, each with a picture in the page's language and theme

#### Scenario: The real case
- **WHEN** the case is read in Persian or English
- **THEN** a site or bot at home breaks while its owner is out, and in four steps they find the cause, fix it, run the new version and check it from the phone, with the assistant or the terminal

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

### Requirement: CLI-204 A story that follows the scroll
A product told in steps SHALL be one shared part of docs/UI.md ("Scroll story"): each step has a label, a title, a text, two or three points and its product picture (CLI-198) in a phone frame. On a wide screen one phone SHALL stay beside the texts and change its picture in step with the scroll. On a small screen, and with reduced motion, each step SHALL stand with its own picture.

#### Scenario: The picture follows the text
- **GIVEN** a screen at least 760px wide and 600px high, and no request for reduced motion
- **WHEN** the text of a step reaches the middle of the screen
- **THEN** the phone beside it shows the picture of that step, whole and below the header

#### Scenario: Each step on its own
- **GIVEN** a phone, or a system that asks for reduced motion
- **WHEN** the story is on the page
- **THEN** every step is there with its text and its own picture, and nothing moves by itself

### Requirement: CLI-200 True words about the console
Every text about Dalan Console SHALL say only what works today, as the table in this change's design says. The connection for Claude and Codex SHALL be called «اتصال امن» / "Secure Connection". No text SHALL say "VPN", promise control of the computer or a remote desktop, say that the terminal must first be turned on (CON-19), promise an automatic model for every chat, give a number of threads, or say what Dalan does not offer.

#### Scenario: Words of the pages
- **WHEN** the texts of `/console`, the home page, the showcase and `/guide/console` are read in both languages
- **THEN** none has "VPN", "remote desktop", "full control", «وی‌پی‌ان», «کنترل کامل» or «ریموت دسکتاپ»
- **AND** none says that the console controls the computer, or that the person turns the terminal on

#### Scenario: The person's own accounts
- **WHEN** the part about accounts and models is read
- **THEN** it says that the person connects their own Claude or Codex account or a local model

### Requirement: CLI-201 The console on the home page
After the products, the home page SHALL have a part for Dalan Console: a title, at most three short points, one product picture (CLI-198) in the page's language and theme, and one button to `/console`. The picture SHALL load only when it comes near the screen.

#### Scenario: The part
- **WHEN** the home page is drawn in Persian or English
- **THEN** the part follows the products, has at most three points and one button, and the button opens `/console`

#### Scenario: Theme and language
- **WHEN** the visitor changes the theme or the language
- **THEN** the picture changes to the one of that theme and language, and the page does not move

### Requirement: CLI-202 The console in the showcase
The showcase SHALL have, after the customers' sites, games, bots and integrations, the part "From Dalan" («از خود دالان») with Dalan Console: a phone and a desktop picture (CLI-198), its name, one line, the preview (CLI-205) and one button to `/console`. It SHALL NOT look like a customer's card: the button stays on the site. Under the page's title a button SHALL jump to the part.

#### Scenario: Its place
- **WHEN** a visitor opens the showcase in Persian or English
- **THEN** the part is the last one, under its own title, and its button opens `/console` in the same tab

#### Scenario: Not lost under the customers' work
- **WHEN** the visitor presses the button under the page's title
- **THEN** the page scrolls to the part

#### Scenario: Still while it loads
- **WHEN** the list of the customers' work arrives late
- **THEN** nothing on the screen jumps: the list keeps its place from the start

### Requirement: CLI-205 A preview of the console a visitor can operate
The showcase's console part SHALL have a preview the visitor operates, in the words of the real console: threads made from one request, each thread's model and why, and the account of the chat. It SHALL use made-up data, say it is a demo, ask the server for nothing, work with touch, keyboard and screen reader, and never move by itself.

#### Scenario: One request, four threads
- **WHEN** the visitor sends the request
- **THEN** three threads work and the fourth waits for them

#### Scenario: Step by step
- **WHEN** the visitor goes on step by step until the end
- **THEN** the fourth thread starts after the three are done, and the chat says that the results are back

#### Scenario: Stop and continue
- **WHEN** the visitor stops a thread and goes on
- **THEN** it does not move, the one that waits for it stays waiting, and "Continue" starts it again

#### Scenario: Another account
- **WHEN** the visitor opens the account button and picks another account
- **THEN** the button shows that account and the chat says that it goes on there, or that it moved as text to Codex

#### Scenario: Keyboard, touch and reduced motion
- **WHEN** the preview is used with the keyboard or by touch at 320px, with reduced motion
- **THEN** every step can be done, nothing animates and the page does not scroll sideways

### Requirement: CLI-203 A title and description of each public page
The HTML of each public page (`/`, `/console`, `/showcase`, `/guide` and its guides, `/faq`, `/about`, `/contact`, `/privacy`, `/changelog`) SHALL have its own Persian title and description, a canonical address and the `og:` title, description, address and picture, all from `Admin:SiteUrl` and the site's own files. The client SHALL set the title of the page in the page's language on each move. Any other page SHALL keep today's title.

#### Scenario: Page source
- **WHEN** a visitor with no script asks for `/console`
- **THEN** the HTML has the console's title and description, `<link rel="canonical">` with `<site>/console`, and an `og:image` on the same site

#### Scenario: Different pages
- **WHEN** the HTML of all public pages is read
- **THEN** no two have the same title or the same description

#### Scenario: English
- **GIVEN** the page language is English
- **WHEN** the visitor goes from `/` to `/console`
- **THEN** the browser's title is the English title of the console page and does not name the country (CLI-41)

## MODIFIED Requirements

### Requirement: CLI-26 Landing page
A visitor and a logged-in user SHALL see at `/` a landing page in the current theme (CLI-35) that says only what Dalan does, its features and its plans, in this order: a hero with one call; a strip of names; the three products (`#plans`, CLI-109); the console part (CLI-201); "Try it now" (`#try`); what you get (CLI-37); the three messages of DESIGN section 13; a security list; a closing call; a footer. It SHALL NOT show install steps other than the one line of "Try it now", or say "tunnel".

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
- **WHEN** a list with tick icons (what you get, security, the guards of a plan) is drawn in Persian or English, at any width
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

### Requirement: CLI-104 A colour per card
Each plan and each "What you get" card SHALL have its own colour (`--tone`): its icon badge, its small label and, on a product with a traffic picture, that picture. On hover a plan card SHALL take a soft tint of its colour and its button SHALL turn light. In each "What you get" and "Why Dalan" card the icon badge and the title SHALL share one line, the title in the middle of the badge's height.

#### Scenario: Colours per card
- **WHEN** the home page opens
- **THEN** the three product badges have three different colours, and the four "What you get" badges four different colours

#### Scenario: Hover
- **WHEN** the pointer is over a plan card
- **THEN** the card is tinted with its colour and its "Get started" button is light

#### Scenario: Title next to the icon
- **WHEN** the home page opens
- **THEN** in each "What you get" and "Why Dalan" card the title stands on the same line as the icon badge, next to it

### Requirement: CLI-109 A plan card is one link
Each product card on the home page SHALL be one link: bots and sites to their guide, the console to `/console`. The cursor SHALL be a hand over all of the card, and a click anywhere on it SHALL do what its button does.

#### Scenario: A click on the picture
- **WHEN** the visitor clicks the picture in the middle of the Sites card
- **THEN** the site guide (`/guide/site`) opens

#### Scenario: The console card
- **WHEN** the visitor clicks anywhere on the console card
- **THEN** `/console` opens

### Requirement: CLI-136 A short hero and a free start
The hero SHALL have only a two-line title naming bots, sites and the console (CLI-126) and one short line saying Dalan is free (owner, 2026-11-29). Its call and the closing call SHALL say "Get started (free)" («شروع کنید (رایگان)») to everyone, logged in or not, and go to `#plans`, never to the chats. The plans section and its menu link SHALL be labelled "Our products" («محصولات ما»).

#### Scenario: Logged in
- **GIVEN** a logged-in user
- **WHEN** the landing page is drawn in Persian or English
- **THEN** the hero button says "Get started (free)", not "Chats", and pressing it goes to `/#plans`

#### Scenario: Few words
- **WHEN** the hero is read in Persian or English
- **THEN** its title has at most nine words and its short line says "free"

### Requirement: CLI-162 The console guide
My apps SHALL have a **Console** button that opens `/guide/console`, a setup flow (CLI-111) that SHALL lead from the account to
a checked installation, with help for errors and the questions people ask after the steps. A visitor SHALL be able to read every
step; only what needs an account (a key, the live box) SHALL ask for the login or be left out.

#### Scenario: Order of the steps
- **WHEN** the guide is read from the top
- **THEN** the steps come in this order: the account and the login; the address of the console; install Dalan (CLI-180); a key and `dalan login`; the one command `dalan console setup --name <name>` with Copy; the passkey; opening the console, with a live box and **Open console**; AI accounts; Secure Connection; the phone and other devices (CLI-182); the first project and chat; the check with one message and with the terminal

#### Scenario: Ready command
- **GIVEN** a builder named `sara` on the console guide
- **WHEN** they make a key
- **THEN** the setup step shows `dalan console setup --name <name>` with the suggested name (CLI-164) and Copy

#### Scenario: Online
- **WHEN** the console site comes online
- **THEN** the live box shows **Open console**, which opens the console site's address

#### Scenario: Still while it loads
- **WHEN** the server's settings arrive late on `/guide/console`, `/guide/bot` or `/guide/site`
- **THEN** nothing on the screen jumps: the page keeps a screen of room until its steps are drawn, so the footer never shows first

#### Scenario: A visitor
- **WHEN** nobody is logged in and `/guide/console` opens in Persian or English
- **THEN** all the steps show with their commands, the first step and the key step have a Log in button, there is no live box, and the server is asked for nothing that needs an account

#### Scenario: Not a builder yet
- **GIVEN** a logged-in user with no verified mobile number
- **WHEN** `/guide/console` opens
- **THEN** all the steps show, and the first step has the button that verifies the number

#### Scenario: What each step needs and gives
- **WHEN** the steps are read in Persian or English
- **THEN** each says the result to expect, and each step that needs something first says it above its action

#### Scenario: What Dalan does by itself
- **WHEN** the setup step is read in Persian or English
- **THEN** it says that this one command keeps the address, starts by itself with the computer and locks the console to it, and it asks for no other command

#### Scenario: Steps that differ by system
- **GIVEN** Windows is chosen in the system picker
- **THEN** the setup step speaks of the Administrator window, the passkey step of the Windows PIN, and the AI step of the official download page
- **WHEN** Linux is chosen
- **THEN** the setup step speaks of the sudo password, and the AI step of the one-press install

#### Scenario: Secure Connection is optional
- **WHEN** the Secure Connection step is read in Persian or English
- **THEN** its title has «اتصال امن» or "Secure Connection", it says it is needed only when Claude or Codex does not open, and it names Settings > Network

#### Scenario: Pictures
- **WHEN** the passkey, login, AI accounts, Secure Connection, phone, first project and check steps are open in either language and theme
- **THEN** each shows its product picture (CLI-198) in that language and theme, with its alt text, its fixed size and a lazy load

#### Scenario: Real errors
- **WHEN** an entry of the error help quotes a message
- **THEN** that message is, word for word, in the code of the agent or the server that prints it

#### Scenario: One definition of a command
- **WHEN** My consoles, the site guide, the console guide, the login guide and `/llms.txt` show a command of the `dalan` program that they share
- **THEN** the client has it in one place (`appGuide.ts`), and `/llms.txt` has the same command

#### Scenario: On a phone
- **WHEN** the guide is open at 320px, 390px and 740 by 360 in both languages
- **THEN** nothing scrolls sideways; the picture stands under its text, and beside it on a computer

### Requirement: CLI-164 A console name that is not the user's
The console guide SHALL suggest the first free of `console`, `shell`, `terminal`, `console2`, `console3`… (SITE-53), never a name made from the user's name, username or account. A user who has a console site (a site with login mode `passkey`) SHALL see it first with its state and **Open console**, and the name field SHALL hold it, so the command on the same computer keeps it (CON-28). No text of the guide SHALL show the user's name.

#### Scenario: New console
- **GIVEN** a builder named `sara`, no console site, `console` taken by another builder
- **WHEN** they open the console guide
- **THEN** the name field holds `shell` and the setup step shows `dalan console setup --name shell`

#### Scenario: Already have one
- **GIVEN** a builder with the passkey site `terminal`, online
- **WHEN** they open the console guide
- **THEN** a card at the top says they already have the console `terminal` with **Open console**, the name field holds `terminal`, and the live box shows it online

### Requirement: CLI-182 The console guide teaches a new device
The console guide (CLI-162) SHALL have, after the console is open, the step of the phone and other devices: a passkey stays on the device that made it; for another phone or computer, open the console on a device with the passkey, Settings > Devices > "Add a device", and scan the QR (it works 5 minutes once); or on the computer run `dalan passkey link` (it asks for the sudo password).

#### Scenario: The steps
- **WHEN** a person opens `/guide/console`
- **THEN** the device step has Settings > Devices > "Add a device", the command `dalan passkey link` and its picture

### Requirement: CLI-180 The console guide for every system, linked from the guides
`/guide` SHALL show three equal cards, bots, sites and the console, each to its guide, and the Documentation menu
of My bots, My apps and Access keys SHALL have the console guide. The console guide's install step SHALL have the
system picker (CLI-135) with Linux, Raspberry Pi, macOS and Windows, first the browser's own system when it is one of
them, and each SHALL show its install line (PowerShell on Windows). No other step SHALL have a picker: they follow this choice.

#### Scenario: From the guide page
- **WHEN** a visitor opens `/guide`
- **THEN** the third card opens `/guide/console`

#### Scenario: Windows
- **GIVEN** the console guide on a Windows browser
- **THEN** the picker has Windows chosen, with the PowerShell install line
- **WHEN** they pick Linux
- **THEN** the Linux install line shows

### Requirement: CLI-126 Plain words for beginners
The texts a beginner reads (landing, about, FAQ, plans, what you get, security list, guide steps, empty states of My bots and My apps, the Login with Dalan switch) SHALL use plain words in Persian and English and SHALL NOT explain how Dalan works inside (no "long polling", "getUpdates", "relay", "tunnel", "public IP", "proxy", "agent" and the like). The developer pages (`/llms.txt`, Bot API reference, code samples, the AI prompt) keep their exact words.

#### Scenario: Landing and empty states
- **WHEN** the beginner texts are read in Persian or English
- **THEN** none says "long polling", "getUpdates", "relay", "tunnel", "public IP", "connects out", "outgoing", "proxy", "hash", "rate limit", "proof of work", "Web Push", "subdomain" or "agent"; they say "no server to buy and no modem setup" instead

#### Scenario: Bots and sites
- **WHEN** the hero, the closing call, the page description and the app manifest are read
- **THEN** they name bots, sites and the console, not bots alone
