# client Specification

## Purpose
The web app people use: a small PWA in plain TypeScript, Persian first, served by the same process, that loads nothing from a foreign host.

## Requirements

### Requirement: CLI-01 The server serves the client
The server SHALL serve the PWA page at `/`, `/bots`, `/apps`, `/privacy`, `/faq`, `/showcase`, `/guide`, `/guide/bot`, `/guide/site` and `/@<bot username>`, and its files (scripts, styles, font, icons) from the same origin. The page SHALL be sent with `Cache-Control: no-cache`, so a new release is seen at the next open. Any other unknown path SHALL get 404.

#### Scenario: Open the site
- **WHEN** a browser asks for `/`
- **THEN** the response is 200 HTML with `Cache-Control: no-cache`

#### Scenario: Open a bot link
- **WHEN** a browser asks for `/@ArcaneBot`
- **THEN** the response is the same page

#### Scenario: Open a public page
- **WHEN** a browser asks for `/privacy`, `/faq`, `/showcase`, `/guide`, `/guide/bot` or `/guide/site`
- **THEN** the response is the same page

#### Scenario: Unknown path
- **WHEN** a browser asks for `/nothing-here`
- **THEN** the response is 404

### Requirement: CLI-02 The client is inside the release
The built client SHALL be embedded in the server binary, so the release stays one executable and one settings file (DEL-03).

#### Scenario: Release holds the page
- **WHEN** the release is published
- **THEN** its folder holds only the executable and the settings file, and the page is inside the executable

### Requirement: CLI-03 Nothing from a foreign host
No built client file SHALL name a foreign host: no `http://` or `https://` address and no `//host` address in any HTML, CSS, JavaScript or manifest file.

#### Scenario: Scan the built files
- **WHEN** the built client files are scanned
- **THEN** no file holds an address of another host

### Requirement: CLI-04 Persian first, English second
The page SHALL start in Persian, right to left. The user SHALL be able to switch to English (left to right) and back, and the choice SHALL be remembered on that device. Every text SHALL exist in both languages.

#### Scenario: First open
- **WHEN** the page is opened for the first time
- **THEN** the language is Persian and the direction is right to left

#### Scenario: Switch language
- **WHEN** the user chooses English
- **THEN** the language is English, the direction is left to right, and the next open starts in English

#### Scenario: No missing text
- **WHEN** the Persian and English text lists are compared
- **THEN** both have the same keys and no text is empty

### Requirement: CLI-05 One ordered message list
The client SHALL keep the messages of a chat in rising `id` order with each `id` once, no matter whether a message arrived live, by sync, as the answer to a send, or more than once. Of two copies of one message the one with the higher `version` SHALL win. A message marked `deleted` SHALL leave the list. A change to a message older than the oldest one loaded SHALL NOT be added to the list.

#### Scenario: Same message twice
- **GIVEN** a list with messages 1 and 2
- **WHEN** message 2 arrives again and then message 3
- **THEN** the list is 1, 2, 3

#### Scenario: Out of order
- **WHEN** message 5 arrives before message 4
- **THEN** the list shows 4 before 5

#### Scenario: Edit
- **GIVEN** message 2 with version 2
- **WHEN** message 2 arrives with version 5 and a new text, and then the old copy with version 2 again
- **THEN** the list shows the new text

#### Scenario: Delete
- **WHEN** message 2 arrives with `deleted` true
- **THEN** message 2 is not in the list

#### Scenario: Change to an old message
- **GIVEN** the list starts at message 50
- **WHEN** an edit of message 3 arrives
- **THEN** the list still starts at message 50

### Requirement: CLI-06 Sync on open and on reconnect
When a chat is opened the client SHALL load the newest messages. Each time the event stream opens again the client SHALL ask for the messages after the highest `version` it has seen in that chat, and SHALL ask again while a full page (`sync_page_size`, REL-18) comes back. A live message that arrives during a sync SHALL NOT make the sync skip older changes.

#### Scenario: Open a chat
- **WHEN** a chat is opened with no messages on the device
- **THEN** the client asks for the newest messages (no `after`)

#### Scenario: Reconnect
- **GIVEN** the highest version on the device is 7
- **WHEN** the event stream opens again
- **THEN** the client asks for the messages after 7

#### Scenario: More than one page was missed
- **GIVEN** a sync answer is a full page
- **WHEN** it arrives
- **THEN** the client asks again after the highest `version` of that page, until a page is not full

#### Scenario: Live message during a sync
- **GIVEN** the highest version on the device is 7 and a sync is running
- **WHEN** a message with version 12 arrives live before the sync answer
- **THEN** the sync still asks after 7 and the changes 8 to 11 are not lost

#### Scenario: Live message for a chat that is not open
- **GIVEN** a chat that was never opened on this device
- **WHEN** a live message arrives for it and the chat is opened later
- **THEN** the client loads the newest messages of that chat

### Requirement: CLI-07 Reply buttons
The client SHALL show the newest bot reply keyboard under the input bar; an empty one removes it, and one on a deleted message (REL-74, REL-75) SHALL count. Each row SHALL keep its buttons on one line of equal widths, never joined or split; `style` colours a button (CLI-13). A tap SHALL send the button's text. `resize` false: a fixed height the rows share; true: one button high per row. `one_time` hides it after a tap. Unless `persistent`, a ⌨ button hides and shows it; a new keyboard shows it.

#### Scenario: Keyboard from the newest message that has one
- **GIVEN** bot message 2 has a keyboard and bot message 4 has none
- **WHEN** the chat is shown
- **THEN** the buttons of message 2 are shown

#### Scenario: Keyboard removed
- **GIVEN** bot message 2 has a keyboard and bot message 4 has an empty keyboard
- **WHEN** the chat is shown
- **THEN** no buttons are shown

#### Scenario: Rows as sent
- **GIVEN** the keyboard has rows of 5, 4 and 3 buttons, the last with style `success`
- **WHEN** the chat is shown at 360 and at 1280 pixels wide
- **THEN** there are three rows of 5, 4 and 3 buttons under the input, the buttons of the row of 3 are wider than those of the row of 5, and the last is green

#### Scenario: One-time keyboard
- **GIVEN** the keyboard has `one_time` true
- **WHEN** the user taps a button
- **THEN** its text is sent, the keyboard is hidden and the ⌨ button shows it again

#### Scenario: Persistent keyboard
- **WHEN** the keyboard has `persistent` true
- **THEN** there is no ⌨ button and the keyboard stays

#### Scenario: Messages cleared
- **GIVEN** the chat shows the buttons of bot message 2
- **WHEN** the user clears the chat
- **THEN** the same buttons are still shown, with no message above them

### Requirement: CLI-08 Reconnect with a growing wait
When the event stream ends the client SHALL open it again after a wait that starts at `reconnect_min_seconds`, doubles after each failed try, never passes `reconnect_max_seconds`, and goes back to the start after a stream opened. The values come from `GET /api/settings` (REL-18).

#### Scenario: Three failures
- **GIVEN** the minimum is 1 second and the maximum is 30
- **WHEN** the stream fails three times in a row
- **THEN** the waits are 1, 2 and 4 seconds

#### Scenario: Never above the maximum
- **WHEN** the stream keeps failing
- **THEN** no wait is longer than the maximum

#### Scenario: Success resets the wait
- **GIVEN** the wait has grown
- **WHEN** a stream opens
- **THEN** the next wait is the minimum again

### Requirement: CLI-09 Installable
The page SHALL link a web app manifest with a name, icons, `display` "standalone" and a start address on the same origin, and SHALL register a service worker from the same origin. On a bot's chat page the link SHALL point to that bot's manifest (REL-54, CLI-55).

#### Scenario: Manifest
- **WHEN** a browser asks for the manifest
- **THEN** it is JSON with a name, `display` "standalone", `start_url` "/" and at least one icon that the server serves

#### Scenario: Service worker
- **WHEN** a browser asks for `/sw.js`
- **THEN** the response is JavaScript with `Cache-Control: no-cache`

### Requirement: CLI-10 Proof of work in the browser
Before it asks for an SMS the client SHALL solve the server's challenge (SEC-06): find a `nonce` such that the SHA-256 hash of `<challenge>.<nonce>` starts with at least `difficulty` zero bits. It SHALL use the browser's own SHA-256 and no outside code.

#### Scenario: Solve
- **WHEN** the client solves a challenge with difficulty 8
- **THEN** the SHA-256 hash of `<challenge>.<nonce>` starts with a zero byte

#### Scenario: Same counting as the server
- **WHEN** the zero bits of the SHA-256 hash of `abc.0` are counted
- **THEN** the count is 2, as on the server

### Requirement: CLI-11 The session renews itself
When a call gets 401 the client SHALL call `POST /api/auth/refresh` once and then try the call again. Calls that get 401 at the same moment SHALL share one refresh. When the second try is 401 too, the client SHALL show the login screen. The refresh call itself and the login calls SHALL NOT be tried again.

#### Scenario: Access token ended
- **GIVEN** a call that gets 401
- **WHEN** the refresh succeeds
- **THEN** the call is sent again and its answer is used

#### Scenario: Two calls, one refresh
- **GIVEN** two calls that get 401 at the same moment
- **WHEN** they are handled
- **THEN** `POST /api/auth/refresh` is called once and both calls are sent again

#### Scenario: Session is over
- **GIVEN** a call that gets 401 and a refresh that gets 401
- **WHEN** the call is tried again and gets 401
- **THEN** the 401 reaches the caller

#### Scenario: Wrong password is not a reason to refresh
- **WHEN** `POST /api/auth/password` gets 401
- **THEN** no refresh is called

### Requirement: CLI-12 Persian digits work
The client SHALL turn Persian and Arabic digits into Latin digits in the phone number and the SMS code before it sends them, because Persian keyboards type them.

#### Scenario: Persian phone number
- **WHEN** the user types `۰۹۱۲۱۲۳۴۵۶۷`
- **THEN** the client sends `09121234567`

#### Scenario: Arabic digits
- **WHEN** the user types the code `١٢٣٤٥٦`
- **THEN** the client sends `123456`

### Requirement: CLI-13 Inline buttons
The client SHALL show a message's inline keyboard under it, rows as sent. A `callback_data` tap SHALL send the press (REL-21), shown in progress (CLI-53); a `url` tap SHALL open the link in a new tab with no referrer, marked ↗ at its top end; a `switch_query` tap SHALL put only `@username`, a space and the query in the input and focus it. `style`: `success` `--brand`, `danger` `--danger`, `primary` `--primary`, in both themes. An `answer` text shows as an alert with `show_alert`, else a note.

#### Scenario: Buttons of a message
- **GIVEN** message 2 has the inline buttons `[[A],[B]]`
- **WHEN** the chat is shown
- **THEN** message 2 has two rows of buttons under it

#### Scenario: Link mark and colour
- **GIVEN** a message has a `url` button and a `callback_data` button with style `danger`
- **WHEN** the chat is shown in light and in dark
- **THEN** the link button has the ↗ mark, and the other is red with text that passes the WCAG AA contrast check

#### Scenario: Fill button
- **GIVEN** a message of @mofidbot has a button with `switch_query` "todo 7"
- **WHEN** the user taps it
- **THEN** the input says "@mofidbot todo 7" and has the focus

### Requirement: CLI-14 Pinned message bar
The client SHALL show the pinned message of the chat (REL-25) in a bar above the messages, taken from the `pinned` field of the newest messages answer and kept up to date by changes: a message with `pinned` true becomes the bar; the bar's message without `pinned`, or deleted, clears it. A click on the bar SHALL close the search, load older pages until the message is there, scroll to it and mark it for a moment; a message that is not in the history gives a short note.

#### Scenario: Pin moves
- **GIVEN** the bar shows message 2
- **WHEN** message 2 arrives without `pinned` and then message 3 with `pinned` true
- **THEN** the bar shows message 3

#### Scenario: Unpin
- **GIVEN** the bar shows message 2
- **WHEN** message 2 arrives without `pinned`
- **THEN** there is no bar

#### Scenario: Jump to an older pinned message
- **GIVEN** the pinned message 2 is older than the loaded page
- **WHEN** the bar is clicked
- **THEN** older pages load until message 2 is there, and the chat scrolls to it

#### Scenario: Pinned message not in the history
- **GIVEN** the pinned message is older than every message the server keeps
- **WHEN** the bar is clicked
- **THEN** older pages load to the start, and a note says it is not in the history

### Requirement: CLI-15 Command menu
When the bot has commands (REL-26), the client SHALL show a menu button by the input. Choosing a command SHALL send `/<command>` as a message.

#### Scenario: Menu
- **GIVEN** the bot set the commands "start" and "help"
- **WHEN** the user opens the menu and picks "help"
- **THEN** the message "/help" is sent

### Requirement: CLI-16 Files in the chat
The client SHALL let the user pick, paste or drop a file (CLI-47), show it in a card, and send it with the card's text as its caption (REL-28); a file over `max_file_size_mb` (REL-18) SHALL be refused before sending. A `file` SHALL show as: a photo or picture document, an image (CLI-89); HTML, a card that opens in the app (CLI-90); voice or audio, the Dalan player; video, a video player; anything else (PDF too), a link with its name and size.

#### Scenario: Kind of view
- **WHEN** messages with a photo, a PNG document, an HTML document, a voice, a video and a PDF document are shown
- **THEN** they use an image, an image, an HTML card, the Dalan player, a video player and a link

#### Scenario: Voice length
- **GIVEN** a voice with `duration` 65
- **WHEN** it is shown and not playing
- **THEN** it says 1:05

#### Scenario: Too big
- **WHEN** the user picks a file over the limit
- **THEN** nothing is sent and a message says the file is too big

### Requirement: CLI-17 Edited messages are marked
A message with `edited` SHALL show a small "edited" mark beside its time.

#### Scenario: Edited
- **WHEN** a message with `edited` is shown
- **THEN** it has the "edited" mark

### Requirement: CLI-18 Unread counts
The bot list SHALL show each bot's `unread` count (REL-14) when it is above 0. While a chat is open and the page is visible, the client SHALL send the read position (REL-32) up to the newest message it shows, only when that is above the last one it sent. While the list is shown, a `message` or `read` event SHALL make the client load the list again, at most once a second.

#### Scenario: Next read position
- **GIVEN** the client sent read position 4
- **WHEN** the newest shown message is 4, and later 6
- **THEN** nothing is sent the first time, and 6 the second time

#### Scenario: Hidden page
- **WHEN** a message arrives while the page is hidden
- **THEN** no read position is sent until the page is visible again

### Requirement: CLI-19 Bot status line
The bot's details (CLI-115) SHALL show "online" when the bot is online, else "last seen" with the time in words ("just now", "N minutes ago", "N hours ago", or the date), else nothing for a bot never seen. The client SHALL ask again every `status_refresh_seconds` (REL-18) while the chat is open.

#### Scenario: Last seen
- **GIVEN** a bot offline whose `last_seen` is 5 minutes ago
- **WHEN** the status is drawn in English
- **THEN** it reads "last seen 5 minutes ago"

#### Scenario: Persian
- **WHEN** the same status is drawn in Persian
- **THEN** it uses Persian words and digits

### Requirement: CLI-20 "Not delivered" mark
A user message with `not_delivered` SHALL show a "not delivered" mark next to its time.

#### Scenario: Mark
- **WHEN** a user message with `not_delivered` true is drawn
- **THEN** its time line ends with the "not delivered" mark

### Requirement: CLI-21 Notifications switch
The account screen SHALL have a notifications switch, shown only when the server has a push key (REL-35). Turning it on SHALL ask the browser's permission, subscribe with the server's key and send the subscription; turning it off SHALL unsubscribe on the server and in the browser. When the browser cannot push (for example an iPhone before "Add to Home Screen") or the permission was denied, the screen SHALL say so instead. Logout SHALL first remove this device's subscription.

#### Scenario: What the switch shows
- **WHEN** the server has no key, the browser cannot push, the permission is denied, or a subscription exists
- **THEN** the switch is hidden, a "cannot" note shows, a "blocked" note shows, or the switch is on

### Requirement: CLI-22 The service worker shows pushes
The service worker SHALL show each push as a notification with its title, body and tag, except when a focused window already shows that chat. A tap SHALL open or focus the chat's address.

#### Scenario: Push while the chat is in front
- **GIVEN** a focused window shows `/@shopbot`
- **WHEN** a push for `/@shopbot` arrives
- **THEN** no notification is shown

#### Scenario: Push while away
- **GIVEN** no window is focused
- **WHEN** a push arrives
- **THEN** a notification with its title, body and tag is shown

#### Scenario: Tap
- **WHEN** the user taps a notification for `/@shopbot`
- **THEN** an open window goes to `/@shopbot` and gets focus, or a new one opens there

### Requirement: CLI-23 Builder request in the account screen
A user with a verified phone SHALL be a builder with no request (AUTH-39): no "become a builder" button and no "waiting for approval". There SHALL be no Builder page (owner, 2026-11-28). A user who cannot build yet SHALL see the next step on My bots and My apps: no phone, a note and a button to Profile (CLI-34); refused, the refused note; `Identity:AutoBuilder` off, the closed note.

#### Scenario: What the account screen shows
- **GIVEN** a user with no phone
- **WHEN** the dashboard opens
- **THEN** there is no Builder page; My bots and My apps are in the menu

#### Scenario: No phone
- **GIVEN** a user with no phone
- **WHEN** My bots or My apps opens
- **THEN** it says building needs a verified mobile number and has a button that opens Profile, and no request button

#### Scenario: Not a builder opens My bots
- **GIVEN** a user who logged in by email, with no phone and builder state `none`
- **WHEN** the user opens "My bots"
- **THEN** the address is `/dashboard/bots`, the title is "My bots", and the page says to verify the mobile first, with its button

#### Scenario: A verified phone
- **WHEN** a user with a verified phone opens My bots
- **THEN** it shows their bots or the empty state with "New bot", and no request button

#### Scenario: Refused
- **GIVEN** a user the admin refused
- **WHEN** My bots opens
- **THEN** it shows the refused note and no button

### Requirement: CLI-24 My bots
`/bots` SHALL list the builder's bots: icon (CLI-50), name, `@username`, online or last seen, a suspended mark; a tap opens `/bots/<username>` (CLI-49). With none, the empty state of CLI-110. With bots, the title row SHALL have "New bot" and Documentation. "New bot" opens `/bots/new` (username, name, optional icon), then the new bot's page with its token shown (CLI-49). The chat list SHALL have a "Create a bot" button that opens `/bots`.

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

### Requirement: CLI-25 Admin screen
The admin screen SHALL have pages: settings (by topic, CLI-83), users (search; approve or refuse a builder request; suspend or unsuspend; open the user's access log), builder requests, bots (search; suspend or unsuspend; open the bot's access log), access log (search by user, bot, phone or address; times shown in UTC and local time) and audit log. A value is checked by its kind before it is sent.

#### Scenario: Settings grouped and checked
- **GIVEN** settings `Relay:MaxTextLength` (number) and `Admin:PageSize` (number)
- **WHEN** the settings page is drawn and the admin types `abc` for a number
- **THEN** they are in the topics "Bots and messages" and "Website and admin panel", and Save is off for `abc`

#### Scenario: Suspended bot in a chat
- **WHEN** a user writes to a suspended bot
- **THEN** the chat shows that the bot is suspended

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

### Requirement: CLI-27 Privacy page and FAQ
The privacy page SHALL say plainly, in both languages, the six points of DESIGN section 13 (showcase only on request, no phone number to bots, no end-to-end encryption, history kept, the home machine is the builder's, the access log). The numbers SHALL come from ADM-14, never from the text. The FAQ SHALL answer the same six points as questions.

#### Scenario: Numbers from the server
- **GIVEN** the public settings say 200 messages, 30 days and 180 days of access log
- **WHEN** the privacy page and the FAQ are drawn in Persian and in English
- **THEN** each has six points, and the numbers 200, 30 and 180 are in them (in the language's digits)

### Requirement: CLI-28 Showcase page
The showcase page SHALL be titled “نمونه‌کارهای مشتریان ما” / “Built by our customers” (menus and buttons say «نمونه‌کارها» / “Showcase”). It SHALL show the listed bots (icon or first letter, name, `@username`, description, category), a filter by category and a "more" button while a full page came back. "Open" SHALL go to `/@username`; a visitor logs in first and then lands in that chat.

#### Scenario: Category names
- **WHEN** the categories `games` and `robots` are drawn
- **THEN** `games` has its Persian or English name and `robots` is shown as it is

#### Scenario: Title and menu
- **WHEN** a visitor opens `/showcase` in Persian or English
- **THEN** the title is the one above, the header link is the short label, and the header fits its row at 760px

### Requirement: CLI-29 Showcase form and review
In "My bots" each bot SHALL have a showcase part: its state (not listed, waiting for review, listed, refused), a form for description and category, an icon picker, and a "leave the showcase" button. It SHALL say that every change waits for review. The admin's Requests page (CLI-118) SHALL have the pending entries (icon, name, username, description, category) and approve and refuse buttons.

#### Scenario: State names
- **WHEN** a bot with no entry, a pending, a listed and a refused entry are drawn
- **THEN** they say "not listed", "waiting for review", "listed" and "refused"

### Requirement: CLI-30 Access keys and ready prompt
For an approved builder or an admin, the account SHALL have a part for AI assistants (`#keys`): the keys (name, made, expires) with delete, "New key" that makes a key and shows it once with Copy, Documentation (CLI-110), and a ready prompt to copy. With no key, the empty state of CLI-110. Access keys is only in the dashboard side menu (owner, 2026-11-28). The prompt SHALL name the site and Bot API addresses (ADM-15), `/llms.txt`, the MCP door and the CLI, and never hold a key.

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

### Requirement: CLI-31 Command line tool
`node dalan.mjs <command>` SHALL read `DALAN_URL` and `DALAN_KEY` and call the builder REST calls with the key: `bots`, `create <username> <name>`, `token <bot id>`, `status <bot id>`. Success: the JSON answer on stdout, exit 0. An error answer: `{"error", "message"}` on stderr, exit 1. No or a wrong command, or a missing variable: the usage, exit 2.

#### Scenario: Create
- **WHEN** `node dalan.mjs create weather_bot Weather` runs against a server
- **THEN** it sends `POST /api/builder/bots` with `Authorization: Bearer <DALAN_KEY>` and the JSON body, prints the answer and exits 0

#### Scenario: Error
- **WHEN** the server answers 409 `username_taken`
- **THEN** stderr has the error code and message and the exit code is 1

#### Scenario: Usage
- **WHEN** it runs with no command, or without `DALAN_KEY`
- **THEN** it prints the usage and exits 2

### Requirement: CLI-32 The site serves the CLI
The site SHALL serve `/dalan.mjs`, one Node file (Node 18 or newer) that needs no package.

#### Scenario: Served by the site
- **WHEN** a browser or `curl` asks for `/dalan.mjs`
- **THEN** the answer is 200 and is the same file as `client/public/dalan.mjs`

### Requirement: CLI-33 Email login screen
When `email_login` is on (AUTH-16), the first login card (CLI-36) SHALL ask for the email address; then the proof of work (CLI-10), then the code and, for a new address, the name. After the code is sent the screen SHALL say that the code was sent and that the person should check the spam folder too. Errors `bad_email`, `email_wait`, `email_limit` and `email_unavailable` SHALL have their own texts in both languages.

#### Scenario: Spam note
- **WHEN** the email code was sent
- **THEN** the screen shows the address and the note to check the spam folder

#### Scenario: Texts
- **WHEN** the client gets `bad_email`, `email_wait`, `email_limit`, `email_unavailable`, `phone_required`, `phone_taken` or `has_phone`
- **THEN** it shows its own text, in Persian and in English

### Requirement: CLI-34 Verify a mobile number in the account screen
A user with no phone (AUTH-04 `has_phone` false) SHALL see a card in the account screen to add a mobile number: the number, the proof of work, then the SMS code (AUTH-26). After success the card SHALL go away and the builder request button SHALL show.

#### Scenario: Level 1 user
- **WHEN** a user with `has_phone` false opens the account screen
- **THEN** the "verify your mobile" card is shown; with `has_phone` true it is not

### Requirement: CLI-35 Light and dark theme
The client SHALL have a light and a dark theme, the device's theme on the first open. The fixed header of every page SHALL have, in the same place, a round theme button (light or dark only) beside a round language button of the same size, a globe that switches Persian and English in one click (CLI-04). The choice SHALL be kept on this device over the device's theme. The new theme SHALL grow as a circle from the button (at once with reduced motion). Code blocks SHALL stay dark in both themes.

#### Scenario: First open follows the device
- **WHEN** a visitor opens the site for the first time on a device that asks for dark
- **THEN** the theme is dark (`data-theme="dark"`), and nothing is kept yet

#### Scenario: Choice is kept
- **WHEN** the visitor presses the theme button twice, starting from light
- **THEN** the theme is dark, then light; there is no third state, and the next open uses the kept choice

#### Scenario: Language button
- **WHEN** the header tools are made in Persian, then in English
- **THEN** the language button is round and shows only the globe (no letters); its name for screen readers says the other language; one click switches the language

#### Scenario: Same size as the theme button
- **WHEN** a page is open in a browser at desktop and at phone width
- **THEN** the language and theme buttons are both 36 by 36 pixels, side by side in the header

### Requirement: CLI-36 One simple login card
The login screen SHALL be one card that opens with the password form (CLI-62). Under it SHALL come one equal button per other way: SMS, GitHub (`/api/auth/github`, when `github_login` is on) and email (when `email_login` is on), new browsers first SMS, returning ones (`dalan.returning`, set after any login) first GitHub. SMS and email SHALL open their form with a "back" button. The development login SHALL be a small link. A `login_error` (AUTH-29) SHALL show and leave the address.

#### Scenario: New browser
- **GIVEN** `github_login` and `email_login` are true and local storage has no `dalan.returning`
- **WHEN** the login screen opens
- **THEN** the buttons under the password form are, in order, SMS, GitHub, email

#### Scenario: Returning browser
- **GIVEN** the person logged in before on this browser
- **WHEN** the login screen opens
- **THEN** the buttons under the password form are, in order, GitHub, email, SMS

#### Scenario: GitHub on
- **GIVEN** `github_login` is true
- **WHEN** the login screen opens
- **THEN** a "Log in with GitHub" button links to `/api/auth/github`

#### Scenario: GitHub off
- **GIVEN** `github_login` is false
- **WHEN** the login screen opens
- **THEN** there is no GitHub button

#### Scenario: Error from GitHub
- **WHEN** the page opens at `/?login_error=github_unavailable`
- **THEN** the login card shows "GitHub cannot be reached now. Log in by email or SMS." in the person's language and the address becomes `/`

#### Scenario: Texts
- **WHEN** the error is `github_state`, `github_denied`, `github_no_email`, `github_unavailable` or `suspended`
- **THEN** it has its own text, in Persian and in English

### Requirement: CLI-37 What you get
The landing page SHALL have a "What you get" section after the plans: four groups in order (bot relay, users and safety, tools for builders, sites and gateway), each with a title, a short text and a list. An item with no mark SHALL be built. An item that is not built SHALL be marked "soon", only in the fourth group, and SHALL name the open change in `openspec/changes` that will build it. No text SHALL say what Dalan does not offer, or "tunnel".

#### Scenario: Ready and soon
- **WHEN** the groups are read in Persian or English
- **THEN** there are four, no thing in the first three is marked soon, and in the fourth the local site, the own domain, the preview links and the local MCP server are not marked soon

#### Scenario: A soon item has an open change
- **WHEN** the soon items are read in Persian and English
- **THEN** each names a folder in `openspec/changes` with a proposal, and the item at the same place in the other language names the same one

#### Scenario: The change is archived
- **GIVEN** a soon item names a change
- **WHEN** a pull request moves that change to `openspec/changes/archive`, or removes it, and leaves the item soon
- **THEN** the client tests fail and name the item and the change

#### Scenario: No not-offered line, no tunnel
- **WHEN** the section is read in Persian or English
- **THEN** it has no line about what Dalan does not offer, and no text of the section says "tunnel"

### Requirement: CLI-38 Guide to run a bot
Anyone SHALL see at `/guide` a choice of plan: a bot or a site. `/guide/bot` (for anyone) and `/guide/site` (CLI-66) SHALL be setup flows (CLI-111) in both languages, with addresses and numbers from the public settings. Each library SHALL read its token from `BOT_TOKEN` and point at Dalan's Bot API, never `api.telegram.org`. The guides SHALL live only on these public pages; the dashboard links to them (CLI-110).

#### Scenario: Guide plan cards
- **WHEN** a visitor opens `/guide` from the public menu
- **THEN** each plan card has its icon at the inline start and its title beside it in the same header row, with a readable primary action to the plan's guide

#### Scenario: Steps use the real addresses
- **GIVEN** the public settings say `bot_api_url` is `https://api.example.ir` and `site_url` is `https://example.ir`
- **WHEN** the flows are made in Persian and in English
- **THEN** the libraries name `https://api.example.ir`, the bot link starts with `https://example.ir/@`, and the talk step says the expiry

#### Scenario: Every library points at Dalan
- **WHEN** the library code is made for `https://api.example.ir`
- **THEN** there are seven libraries (python-telegram-bot, aiogram, pyTelegramBotAPI, Telegraf, grammY, node-telegram-bot-api, Telegram.Bot), each has `https://api.example.ir` and `BOT_TOKEN`, and none has `api.telegram.org`

#### Scenario: A Telegram bot keeps its code
- **GIVEN** the public settings say `bot_api_url` is `https://api.example.ir`
- **WHEN** the first step of `/guide/bot` is read in Persian or English
- **THEN** a note says a Telegram bot keeps its code: only the server address `https://api.example.ir` and the token change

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

### Requirement: CLI-40 Closed gate for an unknown address
An address the site does not know SHALL show a "not found" page instead of the landing page: the site header, the Dalan gate drawn closed, one short sentence and a button to the home page.

#### Scenario: Unknown address
- **WHEN** a visitor or a logged-in user opens `/no-such-page`
- **THEN** the page is "not found", with the closed gate and a button to `/`

### Requirement: CLI-41 English text never names Iran
No English text that the product shows SHALL name Iran: client texts, page titles, meta tags, the manifest, `/llms.txt`, and the error texts of the API. Persian text MAY name ایران. Where the English text spoke of "international internet is cut", it SHALL say it neutrally, for example "Keeps working when outside links are down" or "inside the country".

#### Scenario: Client English texts
- **WHEN** every English text of the client (texts, landing, menus, guides, security list) is read
- **THEN** none contains "Iran" in any case

#### Scenario: Built files
- **WHEN** the built client files (HTML, scripts, manifest) are scanned
- **THEN** none contains "Iran" in any case; Persian "ایران" is allowed

#### Scenario: Server texts
- **WHEN** a visitor reads `/llms.txt`, or sends a bad phone number to `/api/auth/sms`
- **THEN** the text does not contain "Iran" in any case

### Requirement: CLI-39 My apps
"My apps" (`/dashboard/apps`) SHALL list a builder's sites, each row only name, address and online or offline, refreshed every 10 seconds; the row SHALL open the app's page (CLI-140). The title row has "New app" and Documentation; no sites shows the empty state of CLI-110. "New app" opens a form (name, port); Create reserves the name (SITE-24), then shows `dalan http <port> --name <name>` with Copy. Setup steps SHALL be only in the site guide (CLI-38). A non-builder sees how to become one.

#### Scenario: Reserve
- **WHEN** a builder presses "New app", gives the name `mysite` and port `3000`, and presses Create
- **THEN** the name appears in the list, a toast says so, and the form shows `dalan http 3000 --name mysite`; a taken name shows its error

#### Scenario: Only the headers
- **GIVEN** a builder with the apps `shop` and `blog`
- **WHEN** they open "My apps"
- **THEN** each row shows only the name, the address and online or offline, with no Delete and no login switch, and a tap on `shop` opens `/dashboard/apps/shop`

#### Scenario: Guide commands
- **WHEN** a builder opens "My apps"
- **THEN** there is no install line, login command or `dalan service install` on the page

#### Scenario: Not a builder
- **WHEN** a user who is not a builder opens "My apps"
- **THEN** they see the way to become a builder, and no site list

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

### Requirement: CLI-43 Natural, formal Persian
Every Persian text the client shows SHALL be a little formal and use the common Persian word of the glossary in docs/UI.md, never a literal translation. Dalan has bots, not robots: «بات», never «ربات». The showcase is «نمونه‌کارها», never «ویترین». «می‌» and «ها» SHALL be joined with a zero-width non-joiner.

#### Scenario: No literal words
- **WHEN** every Persian text of the client (texts, landing, privacy, FAQ, both guides, the ready prompt) is read
- **THEN** none has «ربات», «رله», «اپ» as a word, «ایجنت», «ادمین», «پلن», «لاگ», «تم:», «گواه کار», «محدودیت سرعت», «سوال‌های رایج», «گفتگو» or «ویترین»

#### Scenario: Joined prefixes
- **WHEN** every Persian text of the client is read
- **THEN** no «می» stands alone before a space

### Requirement: CLI-44 Titles without a full stop
A title, heading, label or button text SHALL NOT end with a full stop, in Persian or English. Sentences in paragraphs, notes and toasts keep theirs.

#### Scenario: No full stop at the end of a title
- **WHEN** every title of the landing (messages, products, offers, hero, closing, labels), of both guides and every title text of the client is read in Persian and in English
- **THEN** none ends with «.»

### Requirement: CLI-45 The chat page is the bot's own page
The chat page SHALL have one header: the bot's icon (showcase icon, else its first letter) and name, as one button that opens its details (CLI-115); then search, the bell, the user menu as a round initial, and the Dalan mark to `/`. It SHALL NOT show `@username`, the status, a Back, language or theme button, or the Dalan name (owner, 2026-11-28). Here the theme is a line of the user menu, before Log out. Search SHALL show only the loaded messages that match it (scenario Search).

#### Scenario: Header parts
- **WHEN** the chat header of `@mofid`, named `Arcane`, is drawn
- **THEN** it shows the letter `A` and `Arcane`, then search, the bell, the user menu and a link to `/`; no `@mofid`, status, Back, language or theme button

#### Scenario: Theme in the menu
- **WHEN** the user opens the user menu on the chat page
- **THEN** a line "Theme: dark" (or light) with its icon comes before Log out, and a press switches the theme

#### Scenario: Search
- **GIVEN** messages "Hello", "the clock" and a file `Clock.png`
- **WHEN** the search has `clock`
- **THEN** only "the clock" and `Clock.png` are shown (text or file name, any case); with an empty search, Escape or ✕, all three are shown

### Requirement: CLI-58 Each line takes its own direction
In a message's text, each line SHALL take its direction from its own first strong letter: a Persian, Arabic or Hebrew letter makes it right to left, a Latin letter left to right. Each line SHALL line up at its own start (right for a right-to-left line). Lines inside a blockquote SHALL do the same. A code block (`pre`) SHALL stay left to right. The client SHALL NOT guess the language; it uses the Unicode bidi rule.

#### Scenario: Latin first line, then Persian
- **WHEN** a bot sends `🧵 Dalan [a37dcb87] · sms-ir` on the first line and `نیازی به تشخیص زبان نیست.` on the next
- **THEN** the first line is left to right at the left, and the second is right to left at the right, with the dot at its left end

#### Scenario: Persian first line, then Latin
- **WHEN** a message has `برنامه:` on the first line and `git push origin main` on the next
- **THEN** the first line is right to left and the second left to right

#### Scenario: Code stays left to right
- **WHEN** a message has a code block with Persian text in it
- **THEN** the code block is left to right

### Requirement: CLI-59 The phone reads the SMS code by itself
The SMS code field SHALL have `autocomplete="one-time-code"`. When the browser has WebOTP (`OTPCredential`), the SMS code screen SHALL ask for the code with `navigator.credentials.get({ otp: { transport: ["sms"] } })`, put the code in the field and send the form. The request SHALL be aborted when the form is sent or the screen is left. The login SMS SHALL end with the line `@<site domain> #<code>`.

#### Scenario: Android reads the code
- **GIVEN** a browser with WebOTP
- **WHEN** the SMS code screen opens and the browser gives the code `123456`
- **THEN** the field holds `123456` and the form is sent

#### Scenario: Browser without WebOTP
- **GIVEN** a browser without `OTPCredential`
- **WHEN** the SMS code screen opens
- **THEN** no credential request is made, and the user types the code

#### Scenario: Refused or left
- **WHEN** the browser refuses the request, or the user leaves the screen first
- **THEN** nothing is filled and no error is shown

#### Scenario: iOS
- **GIVEN** an iPhone and an SMS that ends with `@dalanet.ir #123456`
- **WHEN** the user taps the code field
- **THEN** iOS offers `123456` over the keyboard

### Requirement: CLI-60 Any usual phone format works
Before it sends a phone number (SMS login, password login, development login, verify your mobile), the client SHALL turn an Iranian mobile written in any usual way into `09XXXXXXXXX`: with `+98`, `0098`, `98` or no `0` at the start; with spaces, dashes, dots or brackets; with Persian or Arabic digits (CLI-12); with invisible direction marks. Other text SHALL only get Latin digits, so the server's answer stays the same.

#### Scenario: Copied from contacts
- **WHEN** the user types `+98 912 345 6789`, `0098-912-345-6789`, `(0912) 345 6789` or `9123456789`
- **THEN** the client sends `09123456789`

#### Scenario: Not an Iranian mobile
- **WHEN** the user types `+1 555 123 4567` as a phone
- **THEN** the client sends it as typed, and the server refuses it as before

### Requirement: CLI-61 Send the code again
The code screen SHALL have a "Send again" button, off with a countdown (`m:ss`) for `retry_in` seconds of the sent code, then on. Pressing it SHALL ask a new code for the same phone or email (with a new proof, CLI-10) and start the countdown again. A 429 with `Retry-After` on asking a code SHALL show "Try again in m:ss" with the seconds of the header. No text SHALL send the person to "tomorrow".

#### Scenario: Countdown
- **GIVEN** a code was sent with `retry_in` 120
- **WHEN** the code screen opens
- **THEN** "Send again" is off and shows `2:00`, and it is on after 120 seconds

#### Scenario: Too soon
- **WHEN** asking a code gets 429 `sms_wait` with `Retry-After: 1680`
- **THEN** the screen shows "Try again in 28:00"

### Requirement: CLI-70 Link and merge in the account screen
The account screen SHALL have a card to add a phone (CLI-34), add an email and link GitHub, each only while that way is empty. On `merge_needed` or `/account?merge=1` it SHALL show the merge question from `GET /api/account/merge`, with "Merge" and "Cancel". A refusal SHALL show its own text and no "Merge" button. All texts SHALL exist in Persian and in English.

#### Scenario: The question
- **GIVEN** an email user posts a phone of another account with the right code
- **WHEN** the answer is 409 `merge_needed`
- **THEN** the screen says "This phone already has an account. Merge it into this account?", which account is kept, the bots, sites and chats of each side, and that bots that chatted with the other account get its new chat id

#### Scenario: Cancel
- **WHEN** the person presses "Cancel"
- **THEN** the client sends `DELETE /api/account/merge` and the question closes

#### Scenario: Refused
- **GIVEN** the pending merge is refused with `both_have_products` or `merge_conflict`
- **WHEN** the question shows
- **THEN** it explains why and has no "Merge" button

### Requirement: CLI-62 Logo and password first
The login screen SHALL show the Dalan gate (`client/src/logo.ts`) above the card, white on the `--logo-tile` square, like the app icon, in both themes. The password form (login name, password, "Log in") SHALL be open at once, with no button to press first. A line "or" SHALL separate it from the other ways (CLI-36), and each other way SHALL have its own logo: a phone for SMS, an envelope for email, the GitHub mark for GitHub. `docs/UI.md` SHALL say so.

#### Scenario: Password form is first
- **WHEN** the login screen opens
- **THEN** it has the gate above the card, the password form inside it, and the other ways under the form

#### Scenario: Each way has a logo
- **WHEN** the buttons of the other ways are drawn
- **THEN** each has an icon before its words

### Requirement: CLI-63 Back to where the person came from
After a login the client SHALL show the address the person came from (`next`), taken from `?next=` or from `sessionStorage` key `dalan.next`, which the client SHALL keep before it leaves for GitHub or Google and clear after use (CLI-186). Only an internal path SHALL be accepted. With no accepted address, a login SHALL stay on the address it started from: from `/` the landing page, on a guide (`/guide/...`) with its query (CLI-149).

#### Scenario: Internal path
- **GIVEN** `next` is `/guide/site`
- **WHEN** the login ends
- **THEN** the screen is `/guide/site`

#### Scenario: Foreign address
- **GIVEN** `next` is `//evil.example` or `https://evil.example` or `/\evil.example`
- **WHEN** the login ends on `/`
- **THEN** the address is ignored and the person stays on `/`

#### Scenario: What an internal path is
- **GIVEN** `next` does not start with exactly one `/`, or starts with `//` or `/\`, or has a `\` or a control character, or is longer than 2048 characters, or is `javascript:x`
- **WHEN** the login ends
- **THEN** the address is ignored

#### Scenario: GitHub round trip
- **GIVEN** the person pressed "Log in with GitHub" on `/guide/site`
- **WHEN** GitHub sends them back to `/`
- **THEN** after the login the screen is `/guide/site` and `dalan.next` is empty

#### Scenario: No address
- **GIVEN** the person presses "Log in" on the landing page `/` with no `next`
- **WHEN** the login ends
- **THEN** the screen is the landing page `/`, not My bots, a chat or the console

#### Scenario: A guide with its query
- **GIVEN** a visitor on `/guide/bot?mode=ai` presses Log in
- **WHEN** the login ends
- **THEN** the screen is `/guide/bot?mode=ai`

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

### Requirement: CLI-66 A visitor logs in first
A visitor on `/guide/site` SHALL see no steps, only "Log in first, then the steps come" and a "Log in" button. After the login the same address SHALL show the steps (CLI-63).

#### Scenario: Visitor
- **GIVEN** nobody is logged in
- **WHEN** `/guide/site` opens
- **THEN** the page shows the log in line and button, and none of the steps

### Requirement: CLI-67 Neutral examples
No text, example, test or doc of the product SHALL name a personal or company project. Examples SHALL use `mysite` and `shop`. The default site name of the guide SHALL be made from the user's username, else from the user's name, as lower case letters and digits starting with a letter and at most 20 long, else `mysite`.

#### Scenario: Name from the user
- **GIVEN** the username is `Sara_Rad`
- **WHEN** the default site name is made
- **THEN** it is `sararad`

#### Scenario: No letters
- **GIVEN** the name is written in Persian only and there is no username
- **WHEN** the default site name is made
- **THEN** it is `mysite`

### Requirement: CLI-68 A new page starts at the top
When the person goes to another address of the site (a header or footer link, the menu, a button), the screen SHALL scroll to the top. A link with a `#part` SHALL scroll to that part instead, and the part SHALL show below the sticky header, not under it. Back and Forward SHALL keep the browser's own scroll place. This holds on a phone too, where the header and footer links are far apart.

#### Scenario: Footer link from the bottom
- **GIVEN** the person scrolled to the bottom of the landing page
- **WHEN** they press "About us" in the footer
- **THEN** the About page opens at the top

#### Scenario: Link with a part
- **WHEN** the person presses a link to `/#plans`
- **THEN** the screen scrolls to the plans, not to the top

#### Scenario: The part is below the header
- **WHEN** the person presses "Get started (free)", or opens the address `/#plans`
- **THEN** the top of the plans, with their label, shows below the header

### Requirement: CLI-69 No zoom on a focused field
The page SHALL have the viewport `width=device-width, initial-scale=1` with no `maximum-scale` and no `user-scalable`, and the style sheet SHALL set a font size of at least 16px on every field, so a focused field never zooms the page. A person SHALL still be able to zoom with a pinch or a double tap (owner, 2026-11-25: people with poor eyesight need it).

#### Scenario: Pinch zoom stays
- **WHEN** the page head and the style sheet are read
- **THEN** the viewport says scale 1 with no `maximum-scale` or `user-scalable`, and no `touch-action` stops zoom

#### Scenario: Field size
- **WHEN** the style sheet is read
- **THEN** inputs, selects and text areas are at least 16px

### Requirement: CLI-84 A refused builder
The account screen SHALL show a refused user the note that the admin refused, with the request button. The admin screen SHALL show the state `refused` and an "approve" button for it. The texts SHALL exist in Persian and in English.

#### Scenario: Account screen
- **WHEN** a user in state `refused` opens the account screen
- **THEN** the screen shows the refused note and the request button

#### Scenario: Admin screen
- **WHEN** the admin opens a refused user
- **THEN** the screen says `refused` and has an "approve" button

### Requirement: CLI-56 About page
`/about` SHALL be a public page that says what Dalan does, in the current language only: Persian when Persian is on, English when English is on. It SHALL NOT name the owner. The footer of every public page SHALL link `/about` and `/contact`.

#### Scenario: One language at a time
- **WHEN** the about texts are read in Persian and in English
- **THEN** each has the same number of parts, the Persian has Persian letters and the English has none

#### Scenario: Footer links
- **WHEN** a public page is drawn
- **THEN** its footer links `/about` and `/contact`

#### Scenario: Which screen
- **WHEN** the address is `/about` or `/contact`, for a visitor and for a logged-in user
- **THEN** both get the about page and the contact page, and the server gives the page at both addresses

### Requirement: CLI-57 Contact page

`/contact` SHALL remain a public entry from the footer and SHALL start a conversation through the same service as the support bubble. The form SHALL use the configured text limit and show a useful success or error state. Visitors SHALL be prompted to verify their email. A signed-in user SHALL see their verified email as read only. A guest or user without a verified email SHALL have an editable, required email field and be prompted to verify it.

#### Scenario: Visitor
- **WHEN** a visitor opens the contact page
- **THEN** the email field is empty, required and editable

#### Scenario: Visitor uses Contact us
- **WHEN** a visitor enters from the footer and submits a valid message
- **THEN** the page shows the email verification step for the new conversation

#### Scenario: User with an email
- **WHEN** an account with `sara@example.com` verified opens the contact page
- **THEN** the email field shows that address and is read only

#### Scenario: Signed-in contact
- **WHEN** an account with a verified email sends a message from Contact us
- **THEN** the page uses that email and opens the stored conversation

#### Scenario: Failure
- **WHEN** a field is invalid or the request fails
- **THEN** the page keeps the draft and explains how to continue

### Requirement: CLI-71 Plain button boundaries are visible in both themes

Plain button boundaries SHALL use the canonical control border and reach 3:1 contrast against the page and surface in both themes. Decorative borders SHALL use the decorative line token.

#### Scenario: Explicit and device themes

- **WHEN** a visitor uses either explicit theme or follows the device
- **THEN** the plain button boundary meets the contrast target without strengthening decorative borders

### Requirement: CLI-47 Paste or drop a file
Pasting (Ctrl+V) an image or a file into the input, or dropping a file on the chat, SHALL open the same card as 📎 (CLI-16): a preview of an image or the file name and size, a caption field holding the input text, Send and Cancel. A pasted image with no name SHALL be named `image.<type>`. Pasting only text SHALL paste text as before. Send SHALL go through REL-28, so the bot gets `message.photo` for an image and `message.document` for other files.

#### Scenario: Paste a screenshot
- **WHEN** the user pastes a PNG from the clipboard and sends it with the caption "bug"
- **THEN** the card showed the picture, and the bot gets a photo with caption "bug"

#### Scenario: Paste text
- **WHEN** the user pastes text
- **THEN** no card opens and the text is in the input

#### Scenario: Drop a PDF
- **WHEN** the user drops a PDF on the chat and sends it
- **THEN** the bot gets a document

### Requirement: CLI-48 Message text like Telegram
Message bubbles SHALL use the sizes of Telegram Desktop at the same window width: text 14px with line height 1.35 (Inter for Latin, Vazirmatn for Persian), bubble padding 6px at the top and bottom and 10px at the sides, the time 12px. They SHALL be the same in light and dark, and on phone and desktop widths. The exact values are in one place in `app.css` (`--message-*` tokens).

#### Scenario: Sizes
- **WHEN** a Persian and a Latin message are shown at 360 and at 1280 pixels wide
- **THEN** the text is 14px, the time 12px, in both themes

### Requirement: CLI-49 A bot's own page
`/bots/<username>` SHALL show one of the builder's bots: icon (CLI-50), name with rename, status, its link `<site_url>/@<username>` with Open and Copy, New token and Delete (both ask first), the showcase part (CLI-29), and Documentation (CLI-110). It SHALL NOT show a run guide, code samples or setup steps. The token SHALL show only right after create or New token, until Close or leaving, with a link to the bot guide. Another username SHALL show "bot not found" with a link to `/bots`.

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

### Requirement: CLI-50 Bot icons
The bot icon (REL-51) SHALL show round wherever the bot shows, at `?v=<icon_version>`; with none, or a failed load, the first letter. A picked PNG, JPEG or WebP SHALL open the icon editor: a round frame, drag to move, zoom from the long side at half the frame to 4 times, starting on the middle square; what the picture does not cover is transparent. "Set icon" SHALL upload 512 by 512 within `max_bot_icon_kb`: transparent as PNG, else WebP; else a JPEG on white.

#### Scenario: No icon
- **WHEN** a bot with `icon_version` 0 is in the chat list
- **THEN** its row shows the first letter and asks for no image

#### Scenario: Square cut
- **WHEN** the builder picks a 1200 by 800 picture and taps "Set icon" without a change
- **THEN** the upload is a 512 by 512 JPEG of the middle 800 by 800, at most `max_bot_icon_kb`

#### Scenario: Transparent picture
- **WHEN** the builder picks a PNG with a transparent ground and sets it
- **THEN** the upload is a PNG with the same transparency when it fits `max_bot_icon_kb`, else a WebP that fits; never a JPEG on white while one of them fits

#### Scenario: Zoomed out
- **WHEN** the builder picks an opaque picture, zooms all the way out and taps "Set icon"
- **THEN** the picture is half the icon's width in its middle, the rest is transparent, and the upload is a PNG

#### Scenario: Move and zoom
- **GIVEN** the editor in a right-to-left page on a phone
- **WHEN** the builder zooms in and drags to the right
- **THEN** the picture moves to the right and the frame shows the new part; the frame and the buttons fit the screen

#### Scenario: Cancel
- **WHEN** the builder taps Cancel or presses Esc in the editor
- **THEN** the editor closes and the bot keeps its icon

### Requirement: CLI-51 One address per screen
Each screen SHALL have its own address, and opening it (reload, Back, a shared link) SHALL show that screen: `/chats`, `/@<username>`, `/bots`, `/bots/new`, `/bots/<username>`, `/account`, `/admin`, `/apps`. The user menu SHALL go to these addresses. `/admin` for a non-admin SHALL go to `/chats`. After login the client SHALL open the address asked for, else `/chats`.

#### Scenario: Reload keeps the screen
- **GIVEN** the user is on the account screen
- **WHEN** the page is loaded again
- **THEN** the address is `/account` and the account screen is shown

#### Scenario: Different addresses
- **WHEN** the user opens My bots, then the account, then the chats from the menu
- **THEN** the addresses are `/bots`, `/account` and `/chats`, and Back goes to `/account`, then `/bots`

#### Scenario: Login lands where asked
- **GIVEN** a visitor opens `/bots/new`
- **WHEN** the visitor logs in
- **THEN** the address is `/bots/new`

### Requirement: CLI-52 Reply in the chat
The user SHALL start a reply by a message's menu (right-click, or on a touch screen a long press of half a second with no move) → Reply, Copy or Delete (CLI-224), a double-click, or a swipe to the left; a long press SHALL NOT open the system's menu. A bar above the input SHALL show the quote until ✕, Esc or its message's delete; the next message or file SHALL carry `reply_to` (REL-52). A replying message SHALL show the quote on top; a click on it SHALL go to that message like CLI-14.

#### Scenario: Reply to an answer
- **GIVEN** a bot answer in the chat
- **WHEN** the user opens its menu and picks Reply, then sends "ok"
- **THEN** the message "ok" has `reply_to` of that answer and shows its quote

#### Scenario: Long press on a phone
- **GIVEN** a touch screen
- **WHEN** the user holds a finger on a bot message for half a second without moving
- **THEN** the menu with Reply, Copy and Delete opens there, and Copy puts the message text on the clipboard

#### Scenario: A scroll is not a long press
- **WHEN** the finger moves more than 10 pixels before the time
- **THEN** no menu opens

#### Scenario: Cancel
- **GIVEN** the reply bar is open
- **WHEN** the user presses ✕
- **THEN** the bar is gone and the next message has no `reply_to`

#### Scenario: Quote line
- **GIVEN** a message replies to a bot message "line one\nline two"
- **WHEN** the chat is shown
- **THEN** the quote shows the bot's name and "line one"

#### Scenario: Target deleted
- **GIVEN** a message replies to message 2, and message 2 was deleted
- **WHEN** the chat is shown
- **THEN** the quote says "Deleted message"

#### Scenario: Quote with no text
- **GIVEN** message 2 is not loaded, and a message has `reply_to` with `deleted` true
- **WHEN** the chat is shown
- **THEN** the quote says "Deleted message"

#### Scenario: Target goes while the bar is open
- **GIVEN** the reply bar quotes message 2 and the box has the text "ok"
- **WHEN** message 2 is deleted on another device
- **THEN** the bar closes and the box still has "ok"

### Requirement: CLI-53 Press in progress
After a tap on a `callback_data` button, that button SHALL show a moving skeleton and every button of that message SHALL be locked, until an `answer` event for that press arrives, the message comes again with a higher version, the press fails, or `press_wait_seconds` (REL-18) pass. With reduced motion, the skeleton SHALL not move.

#### Scenario: Wait for the bot
- **GIVEN** message 2 has buttons A and B
- **WHEN** the user taps A
- **THEN** A is marked in progress and A and B do not take taps

#### Scenario: The bot answers
- **GIVEN** A is in progress for press "77"
- **WHEN** an `answer` event for press "77" arrives, or message 2 arrives with a higher version
- **THEN** A and B take taps again

#### Scenario: No answer
- **GIVEN** A is in progress and `press_wait_seconds` is 15
- **WHEN** 15 seconds pass with no answer
- **THEN** A and B take taps again

### Requirement: CLI-54 Formatted text
The client SHALL draw a message's entities (REL-53) with DOM elements and text nodes only, never by reading the text as HTML: `bold`, `italic`, `underline`, `strikethrough`, `code` and `pre` (monospace, `pre` as a block), `text_link` (opens in a new tab without referrer), `spoiler` (hidden until tapped), `blockquote` and `expandable_blockquote` (closed to three lines until tapped). Entities inside each other SHALL nest.

#### Scenario: Bold
- **GIVEN** "hi Ali" with a `bold` entity at 3 length 3
- **WHEN** the message is drawn
- **THEN** "Ali" is in a bold element and "hi " is plain text

#### Scenario: Markup stays text
- **GIVEN** a text `<img src=x onerror=alert(1)>` with a `bold` entity over it
- **WHEN** the message is drawn
- **THEN** the bold element holds that text as text, and there is no `img` element

#### Scenario: Nested
- **GIVEN** "abc" with `bold` 0..3 and `italic` 1..2
- **WHEN** the message is drawn
- **THEN** the italic "b" is inside the bold element

### Requirement: CLI-55 Install a bot
On a bot's chat (`/@username`) the page SHALL link `/@username/manifest.webmanifest`, its `rel="icon"` and `rel="apple-touch-icon"` SHALL be `/@username/icon` (REL-54) and its title the bot's name; elsewhere Dalan's. In a browser tab, going between a bot's chat and any other screen (or another bot) SHALL load the page anew, since Safari reads the manifest only at load. So Install and "Add to Home Screen" there have the bot's address, icon and name.

#### Scenario: Bot page
- **WHEN** the chat of @mofidbot is shown
- **THEN** the manifest link is `/@mofidbot/manifest.webmanifest`, both icon links are `/@mofidbot/icon`, and the title is the bot's name

#### Scenario: Back to the list
- **WHEN** the user goes from the chat to `/chats`
- **THEN** the manifest link is `/manifest.webmanifest`, the icon link is `/icons/icon.svg` and the apple-touch-icon link is `/icons/icon-192.png`

#### Scenario: Into a chat in a browser tab
- **GIVEN** a browser tab, not an installed app, on `/dashboard/chats`
- **WHEN** the user opens the chat of @mofidbot, or goes back from it
- **THEN** the page loads anew at the new address

#### Scenario: In an installed app
- **GIVEN** the installed app
- **WHEN** the user opens a chat
- **THEN** the page does not load anew

### Requirement: CLI-72 Copyright and version in the footer
Under the footer columns of every public page SHALL be one small grey line: `© <this year> Dalan <version>` in English and `© <this year in Persian digits> دالان <version>` in Persian. `<version>` (OPS-17) SHALL come from `GET /api/public/settings` (`version`), because `/health` is private (OPS-06); it SHALL keep Latin digits and read left to right in both languages. Without a version like `v1.1.0` (no answer, or a local run) the line SHALL have none.

#### Scenario: Live version
- **GIVEN** the public settings give `version` `v1.1.0` in 2026
- **WHEN** an English public page opens
- **THEN** the footer line is `© 2026 Dalan v1.1.0`

#### Scenario: Persian
- **WHEN** the same page opens in Persian
- **THEN** the line is `© ۲۰۲۶ دالان v1.1.0`, with the version left to right

#### Scenario: No version
- **WHEN** the public settings fail, or give `dev`
- **THEN** the line is `© <this year> Dalan` with no version

### Requirement: CLI-73 Footer at the bottom
On a public page shorter than the screen, the footer SHALL sit at the bottom of the screen; on a longer page it SHALL come after the content. The footer SHALL NOT be fixed while scrolling and SHALL NOT cover content, at every screen size (320px to wide, portrait and landscape).

#### Scenario: Short page
- **WHEN** a page with little content (for example `/contact`) opens on a 1920 by 1080 screen
- **THEN** the bottom of the footer is at the bottom of the screen, and the free space is above the footer

#### Scenario: Long page
- **WHEN** the landing page opens on a 360 by 740 phone
- **THEN** the footer comes after the last section, and only shows after scrolling to the end

### Requirement: CLI-74 Command suggestions while typing
When the input starts with `/` and has no space, the client SHALL list above it the bot's commands (REL-26) whose name starts with the typed text, ignoring case, in the bot's order, each with `/command` and its description. A click, a tap or Enter on the marked row SHALL send `/command`; Tab SHALL put `/command ` in the input. The list SHALL close when nothing matches, after a space, when the input is empty, and when a message is sent.

#### Scenario: Slash shows all
- **GIVEN** the bot set the commands "start", "ticket" and "help"
- **WHEN** the user types `/`
- **THEN** the list shows `/start`, `/ticket` and `/help` with their descriptions, in that order

#### Scenario: Narrow by the start
- **WHEN** the user types `/TiC`
- **THEN** the list shows only `/ticket`, marked

#### Scenario: Send by Enter or tap
- **WHEN** the list shows `/ticket` marked and the user presses Enter, or taps it
- **THEN** the message `/ticket` is sent, the input is empty and the list is closed

#### Scenario: Complete with Tab
- **WHEN** the list shows `/ticket` marked and the user presses Tab
- **THEN** the input is `/ticket ` and the list is closed

#### Scenario: Closed
- **WHEN** the user types `/xyz`, or `/ticket 12`, or text not starting with `/`, or the bot has no commands
- **THEN** no list is shown

#### Scenario: Move and close
- **WHEN** the list is shown and the user presses ↓, ↑ or Escape
- **THEN** the mark moves down or up from the first row, or the list closes; the page reads left to right in both languages

### Requirement: CLI-75 Connection ring
The client SHALL NOT show a bar or toast while its event stream (CLI-08) is down. Instead a thin ring SHALL turn around the bot's icon in the chat header, or around the Dalan logo on other screens, until the stream opens again. Hovering the icon SHALL show "Connected" or "Connecting…" in the page language, and a hidden `role="status"` text SHALL say the same to screen readers.

#### Scenario: Stream down in a chat
- **GIVEN** the chat of @mofidbot is open
- **WHEN** the event stream ends
- **THEN** a turning ring shows around the bot's icon, no bar shows at the top, and the page does not move

#### Scenario: Back
- **WHEN** the stream opens again
- **THEN** the ring goes away and the status text says "Connected"

#### Scenario: Other screens
- **WHEN** the stream is down on the chat list
- **THEN** the ring turns around the Dalan logo in the header

#### Scenario: Tooltip
- **WHEN** a mouse hovers the bot's icon in English, while connected and then while connecting
- **THEN** the tooltip is "Connected", then "Connecting…"

#### Scenario: Reduced motion
- **GIVEN** the device asks for reduced motion
- **WHEN** the stream is down
- **THEN** the ring is shown still and dashed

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

### Requirement: CLI-77 Settings area
The account screen SHALL be a settings area: a side menu and one section per page, each at its own address: `/account/profile`, `/account/security`, `/account/notifications`, `/account/preferences` and `/account/keys` (only an approved builder or an admin). The old `/account/builder` SHALL open My bots (CLI-23). `/account` SHALL open Profile at 760px and wider, and the menu list below. A section page SHALL show a breadcrumb, a title, a description and rows.

#### Scenario: Desktop
- **WHEN** a user opens `/account` in a 1280px wide browser
- **THEN** the side menu shows the Account group, the current item is Profile, and the page shows `Settings › Profile` with the username, phone and email rows

#### Scenario: One address per section
- **WHEN** the user picks "Login and security", then presses Back
- **THEN** the address was `/account/security`, and Back shows Profile again

#### Scenario: A row's button
- **WHEN** a row's value is changed
- **THEN** its button is primary, and plain again when the value is as saved

#### Scenario: Builder group
- **GIVEN** a user who is not an approved builder or an admin
- **WHEN** the settings area opens
- **THEN** there is no Building group, `/account/keys` opens Profile and `/account/builder` opens My bots

#### Scenario: Builder section
- **GIVEN** an approved builder
- **WHEN** the settings area opens
- **THEN** the Building group has only Access keys

#### Scenario: Login methods
- **GIVEN** a user with a password and a phone, no email and no GitHub
- **WHEN** Login and security opens
- **THEN** Password and Phone show "Connected", Email and GitHub show "Not connected" with "Set up" and "Link"

#### Scenario: Preferences
- **WHEN** the user picks "Dark" or "English" in Preferences
- **THEN** the theme or the language applies at once, and that radio card is the chosen one

#### Scenario: Phone
- **WHEN** `/account` opens on a 360px phone
- **THEN** it shows the menu as a list of rows; picking Notifications opens `/account/notifications` with "‹ Settings" at the start

#### Scenario: Quiet buttons
- **WHEN** the Profile page opens
- **THEN** no button on it is primary; after the username is changed, its "Save" is primary

### Requirement: CLI-78 Grouped user menu
The user menu SHALL open with the user's name and, in grey, the phone or the email. Under it SHALL come groups with an icon per item and a line between groups: My bots, Chats, My apps; then Dashboard; then Log out alone. Dashboard SHALL open `/dashboard` for everyone (owner, 2026-11-27); Settings and Admin are in the dashboard's side menu.

#### Scenario: Admin
- **GIVEN** an admin with the email `a@example.com` and no phone
- **WHEN** the user menu opens
- **THEN** it shows the name, `a@example.com` in grey, then three groups: (My bots, Chats, My apps), (Dashboard), (Log out), each item with an icon, and Dashboard opens `/dashboard`

#### Scenario: Not an admin
- **WHEN** a user who is not an admin opens the menu
- **THEN** the second group has only Dashboard, which opens `/dashboard`

### Requirement: CLI-81 One dashboard for signed-in pages
Every signed-in page except a bot's chat SHALL be in one dashboard frame at `/dashboard/...` with a side menu in groups: Workspace (Chats, My bots and My apps, for every user; CLI-23 says what My bots and My apps show to a user who cannot build yet), Account (the sections of CLI-77), and Admin only for an admin. The old addresses (`/account/*`, `/chats`, `/bots`, `/apps`, `/admin`) SHALL redirect to their new place. An admin page opened by a user who is not an admin SHALL show "Not found".

#### Scenario: Common user
- **GIVEN** a user who is not a builder or an admin
- **WHEN** the dashboard opens
- **THEN** the menu has Workspace with Chats, My bots and My apps, and Account; there is no Building or Admin group

#### Scenario: Admin
- **GIVEN** an admin
- **WHEN** the dashboard opens
- **THEN** the menu also has the Admin group with its nine items: Overview, Requests, Users, Bots, Messages, Settings, Access log, Audit log, Backup

#### Scenario: Typed admin address
- **GIVEN** a user who is not an admin
- **WHEN** the user opens `/dashboard/admin/settings`
- **THEN** the page says "Not found" and shows no admin data

#### Scenario: Old address
- **WHEN** a user opens `/admin` or `/bots`
- **THEN** the address becomes `/dashboard/admin` or `/dashboard/bots`

#### Scenario: The menu takes every click
- **GIVEN** a wide window and a workspace page with a list (My bots with two bots)
- **WHEN** the user moves the pointer over a side menu item and clicks it
- **THEN** the item is the top element there, and its page opens

### Requirement: CLI-82 Admin overview
The first admin page SHALL show cards with counts, each a link to its page: users (and new in the last 7 days), bots (and online now), builder and showcase requests waiting, unread support messages, sites online.

#### Scenario: Waiting requests
- **GIVEN** two builder requests and one showcase request wait
- **WHEN** an admin opens the overview
- **THEN** the requests card says 3 and opens Requests

### Requirement: CLI-83 Readable admin settings
The admin settings page SHALL open with a list of topics, each with an icon, one line and its count of changes. A topic SHALL open at `/dashboard/admin/settings/<topic>` with Back, in titled groups, the rare settings in a folded "Advanced". Every setting SHALL be in exactly one topic. The search SHALL look in all topics by name, help and key and name the topic; "Changed only" SHALL filter. A row SHALL have its name and help in the page language and "Needs restart"; the key SHALL NOT show.

#### Scenario: Every setting has one place
- **WHEN** the tests compare the topics with the described settings
- **THEN** each setting is in exactly one group of one topic; a new one with no topic fails the test by its key

#### Scenario: Readable row
- **WHEN** the admin opens "Files, data and backup" in English
- **THEN** the address is `/dashboard/admin/settings/data`, `AccessLogRetentionDays` shows as "Access log kept for" with "days" and its help and no key, and Back opens the list

#### Scenario: Changed and restart
- **GIVEN** a setting whose value differs from its start value, and one that applies only after a restart
- **WHEN** the settings page shows them
- **THEN** the first has its default in words and "Back to default" (CLI-208), its topic says "1 changed", and the second has "Needs restart"

#### Scenario: Risky
- **WHEN** the admin changes the Bot API address and presses Save
- **THEN** a question shows the old and the new value, and nothing saves until the admin confirms

#### Scenario: Search
- **WHEN** the admin types "log", or `AccessLogRetentionDays`, in the search box
- **THEN** only settings whose name, help or key has it show, under the names of their topics, and no key is on the page

#### Scenario: A setting with no topic
- **GIVEN** the server lists a setting this client does not know
- **WHEN** the settings page opens
- **THEN** it is in "Other settings", the last topic

### Requirement: CLI-92 Second factor in the app
"Login and security" (CLI-77) SHALL have a second-factor card: Set up shows the QR, the secret and a code box; a right code shows the recovery codes once with Copy and Download. On `totp_required` the login screen SHALL ask for the code or a recovery code, with a checkbox "Don't ask for the code on this device", off at first, sent as `trust` (AUTH-44). While it is on, the card SHALL list trusted devices with Forget and "Forget all" (AUTH-45); an admin's has no Turn off.

#### Scenario: Set up
- **WHEN** the user presses Set up and types the code from the authenticator app
- **THEN** the card says it is on, and the ten recovery codes show once

#### Scenario: Login step
- **GIVEN** a password login answered `totp_required`
- **WHEN** the user types a right code
- **THEN** the login finishes as usual

#### Scenario: Trust this device
- **GIVEN** the login step
- **WHEN** the user ticks "Don't ask for the code on this device" and sends a right code
- **THEN** the call has `trust` true; without the tick it has `trust` false

### Requirement: CLI-91 Offline bar in the chat
While the bot of the open chat is offline (its status, CLI-19, has `online` false), the chat SHALL show a bar above the input. The bar SHALL name the bot as `@username`, say it will not answer now, and say messages wait and show "not delivered" if it does not come back in time. It SHALL NOT show for an online or suspended bot (CLI-25). Sending is not blocked.

#### Scenario: Bot offline
- **GIVEN** the chat of `@mofid` is open and its status is `online` false, with or without `last_seen`
- **WHEN** the status is drawn in English
- **THEN** a bar above the input says "@mofid is offline and won't answer now" and mentions "not delivered"

#### Scenario: Bot comes back
- **GIVEN** the offline bar is shown
- **WHEN** the next status is `online` true
- **THEN** the bar is hidden

#### Scenario: Status call fails
- **WHEN** a status call fails
- **THEN** the bar stays as it was (hidden before the first status)

#### Scenario: Suspended
- **WHEN** a suspended bot is offline
- **THEN** the bar is hidden; the suspended error shows instead

### Requirement: CLI-85 Enter like Telegram
In the message box and in the big editor (CLI-87), the client SHALL decide Enter by the pointer, read from `matchMedia("(pointer: coarse)")` at each key press and never from the user agent. Fine pointer: Enter SHALL send; Shift+Enter or Ctrl+Enter SHALL add a new line. Coarse pointer: Enter SHALL add a new line, and only the Send button SHALL send. While an IME is composing (`isComposing`), Enter SHALL never send.

#### Scenario: Computer
- **GIVEN** the pointer is fine and the box has "Hi"
- **WHEN** the user presses Enter
- **THEN** "Hi" is sent

#### Scenario: New line on a computer
- **GIVEN** the pointer is fine
- **WHEN** the user presses Shift+Enter, then Ctrl+Enter
- **THEN** nothing is sent and the box has two new lines, each removed by one undo

#### Scenario: Phone
- **GIVEN** the pointer is coarse and the box has "Hi"
- **WHEN** the user presses Enter
- **THEN** nothing is sent and the box has "Hi" and a new line; the Send button sends it

#### Scenario: IME
- **GIVEN** the pointer is fine and an IME is composing
- **WHEN** the user presses Enter
- **THEN** nothing is sent

### Requirement: CLI-86 The message box grows
The message box SHALL grow with its text up to `--compose-max-height` (about six lines, at most 30% of the screen height, like Telegram) and then scroll. Its buttons SHALL keep their size at the bottom. After a send it SHALL be one row high again.

#### Scenario: Long text
- **WHEN** the user types 30 lines
- **THEN** the box is about six lines high and scrolls, and Send stays its own size at the bottom

#### Scenario: After send
- **WHEN** the user sends 5 lines
- **THEN** the box is one row high and empty

#### Scenario: No scrollbar before the largest size
- **WHEN** the box is empty, or holds one to five short lines
- **THEN** the box shows no scrollbar

#### Scenario: Only the message list scrolls
- **WHEN** a chat is open on a computer or a phone
- **THEN** the page itself is never taller than the window; only the message list (and the box past its largest size) scrolls

### Requirement: CLI-87 Big editor
Over 3 lines of text (wrapped lines count), a small expand button (two diagonal arrows) SHALL show in the box's corner. It SHALL open a modal with the same box: full screen on a coarse pointer or under 600px, otherwise large in the middle. It SHALL have Send and Close; Close and Esc SHALL keep the text, selection and undo. CLI-85 SHALL apply in it. Ctrl+B and Ctrl+I (Cmd on macOS) SHALL put `**` and `_` around the selection.

#### Scenario: Button shows
- **WHEN** the box has 3 lines, then 4
- **THEN** the expand button is hidden, then shown

#### Scenario: Same text
- **GIVEN** the box has 4 lines
- **WHEN** the user opens the editor, adds a line, and presses Esc
- **THEN** the box has the 5 lines and the editor is closed

#### Scenario: Send from the editor
- **WHEN** the user presses Send in the editor
- **THEN** the text is sent, the editor is closed, and the box is empty and one row high

#### Scenario: Bold
- **GIVEN** "hello world" with "world" selected in the editor
- **WHEN** the user presses Ctrl+B
- **THEN** the text is "hello **world**"

### Requirement: CLI-88 A draft per chat
Each chat SHALL keep its unsent text when the user opens another chat or reloads the page, kept only in this browser for this user. A send SHALL remove the draft; logout SHALL remove every draft. The box SHALL keep `dir="auto"`, the font and the theme.

#### Scenario: Switch chats
- **GIVEN** the user typed "half" in the chat with bot A
- **WHEN** they open bot B, then bot A again
- **THEN** bot B's box is empty and bot A's box has "half"

#### Scenario: Logout
- **GIVEN** drafts in two chats
- **WHEN** the user logs out
- **THEN** no draft is left in the browser

### Requirement: CLI-89 Photos in the chat
A photo, and a document of type `image/jpeg`, `image/png`, `image/gif` or `image/webp`, SHALL show as a picture in its message. A tap or click SHALL open a full-screen viewer with pinch zoom, double-tap zoom, pan while zoomed, Download and Close. Esc SHALL close it. Any other image type (for example SVG) SHALL stay a download.

#### Scenario: Picture sent as a document
- **WHEN** a bot sends `chart.png` with `sendDocument`
- **THEN** the message shows the picture, not a link

#### Scenario: SVG
- **WHEN** a bot sends `logo.svg` of type `image/svg+xml`
- **THEN** the message shows a download link

#### Scenario: Open and close
- **WHEN** the user taps the picture, then presses Esc
- **THEN** the viewer opens with Download and Close, then closes and the focus is back on the message

#### Scenario: Double tap
- **WHEN** the user double-taps the open picture, then double-taps again
- **THEN** it zooms in at that point, then back to its full size

### Requirement: CLI-90 HTML files open in the app
A document of type `text/html`, or of no clear type named `.html` or `.htm`, SHALL show as a card with its name, size and "Open". Open SHALL get a view link (REL-57) and show it full screen in the app in `<iframe sandbox="allow-scripts allow-popups">`, never `allow-same-origin`. The viewer SHALL have Close, Download and "Open in a new tab"; Esc SHALL close it. The frame SHALL get the focus on load.

#### Scenario: Card
- **WHEN** a bot sends `sprint-review.html` of 1.2 MB
- **THEN** the message shows a card "sprint-review.html", "1.2 MB" and "Open"

#### Scenario: Open on a computer
- **GIVEN** the Fullscreen API works
- **WHEN** the user presses Open
- **THEN** the viewer is full screen with the frame focused, and the frame's `sandbox` is exactly `allow-scripts allow-popups`

#### Scenario: Keys and swipes reach the page
- **WHEN** the viewer has loaded the file
- **THEN** the frame has the focus, and the page's own keys (← →) and swipes work in it

#### Scenario: Open on an iPhone
- **GIVEN** the Fullscreen API does not work
- **WHEN** the user presses Open
- **THEN** a fixed layer covers the screen inside the safe areas, and the chat under it does not scroll

#### Scenario: Turn a page
- **GIVEN** the sample report is open in the viewer, in WebKit as an iPhone and in Chromium
- **WHEN** the user presses → and then swipes left
- **THEN** the report shows its second and then its third page

#### Scenario: Close
- **WHEN** the user presses Close, or Esc, or leaves full screen
- **THEN** the viewer and its frame are gone and the chat is as before

#### Scenario: Viewer off
- **GIVEN** no view host is set
- **WHEN** a bot sends `page.html`
- **THEN** the card shows Download and no Open

### Requirement: CLI-79 Calendar choice
Preferences (CLI-77) SHALL let the user show dates in the Persian (Jalali) or the Gregorian calendar, as two radio cards with today's date as the example. The choice SHALL apply at once to every date the client shows and be kept on the device. With no choice, Persian SHALL use Jalali and English Gregorian.

#### Scenario: Default
- **WHEN** a key's expiry is shown in Persian with no choice made
- **THEN** it is a Jalali date in Persian digits

#### Scenario: Gregorian in Persian
- **GIVEN** the user chose Gregorian
- **WHEN** the same date is shown in Persian
- **THEN** it is a Gregorian date with Persian month names and digits

### Requirement: CLI-93 Admin tables and detail pages
Users and Bots in the admin dashboard SHALL open as tables of everyone, newest first, with "More" for the next page and a search box above that narrows them. Users: name and username, phone or email, builder state, bots, joined, last active, a suspended mark. Bots: name, username, owner, chat users, last seen, a suspended mark. A row SHALL open `/dashboard/admin/users/{id}` or `/dashboard/admin/bots/{id}`: the details, the actions, and the user's bots or the bot's owner as links.

#### Scenario: Users without a search
- **GIVEN** five users
- **WHEN** an admin opens Users
- **THEN** a table shows all five, the newest first, with no search typed

#### Scenario: A user's page
- **WHEN** an admin clicks the row of user 7, who owns two bots
- **THEN** the address is `/dashboard/admin/users/7`, the page shows the user's details and actions, and two bot rows that open their pages

#### Scenario: Not an admin
- **WHEN** a user who is not an admin opens `/dashboard/admin/users/7`
- **THEN** the page is "Not found"

### Requirement: CLI-94 Colored titles on public pages
The accent line of each big title on public pages (the home page hero and section titles) SHALL be drawn in a gradient of five colors (`--rainbow`, its own set for the dark theme), as text. The gradient SHALL move slowly along the text, like ngrok's titles; with `prefers-reduced-motion` it SHALL stand still. In Persian it SHALL run from the right.

#### Scenario: Home page title
- **WHEN** the home page opens
- **THEN** the second line of the hero title is the colored gradient, moving slowly

#### Scenario: Reduced motion
- **GIVEN** the system asks for reduced motion
- **WHEN** the home page opens
- **THEN** the title is colored and does not move

### Requirement: CLI-95 A new email login says it makes an account
When the email login's code is right but the address belongs to no account (the server asks for a name), the login screen SHALL say, above the name box, that this makes a new account, and that someone who already has an account with a mobile number SHALL log in with it and add the email in Profile instead. The same note SHALL show for a GitHub login that would make a new account.

#### Scenario: New address
- **GIVEN** no account has `sara@example.com`
- **WHEN** Sara enters the right email code
- **THEN** the name box shows with the note that a new account will be made and how to add the email to an existing one

### Requirement: CLI-96 The bell
Every signed-in page SHALL have a bell in the header with the unread count (none when 0). It SHALL open a panel with only the unread notices, newest first, and "More"; opening it SHALL mark the shown ones read, so a read notice never shows in the bell again. A notice with a link SHALL open it. The panel SHALL link to the inbox page (CLI-127). A push for a notice SHALL open its link (CLI-22). The count SHALL refresh with the live stream, on each screen change, or when the inbox page changes it.

#### Scenario: Unread
- **GIVEN** two unread notices
- **WHEN** the user opens any signed-in page
- **THEN** the bell shows 2; after the panel opens it shows none

#### Scenario: Read once
- **GIVEN** the user opened the bell and saw a notice
- **WHEN** the user opens the bell again
- **THEN** that notice is not in it; the inbox page still has it, as read

#### Scenario: Open a notice
- **WHEN** the admin taps the notice of a new site
- **THEN** that user's admin page opens

### Requirement: CLI-97 Login with Dalan for builders
Each site in My apps SHALL have "Login with Dalan": a switch, the client id, a "New secret" button that shows the secret once with Copy, the discovery address, and a switch "Visitors log in with Dalan first" (SITE-26). `/guide/login`, in both languages, SHALL explain both ways step by step with the addresses from the public settings and short examples (Node, Python, PHP, PocketBase); `/llms.txt` SHALL have the same.

#### Scenario: Turn on in My apps
- **WHEN** the owner of `shop` turns on Login with Dalan
- **THEN** the card shows client id `shop`, the secret once with Copy, and the discovery address

#### Scenario: The guide
- **WHEN** a visitor opens `/guide/login` in Persian
- **THEN** it shows both ways with this server's addresses and the examples

### Requirement: CLI-98 Toasts do not pile up
A toast with the same text as one already shown SHALL replace it, so the same text is never shown twice at once. At most 3 toasts SHALL be shown at once; a new one SHALL remove the oldest.

#### Scenario: The same error on each screen
- **GIVEN** a slow network where each screen's call fails
- **WHEN** the user opens five dashboard pages in a row
- **THEN** one "Failed" toast is shown, and the menu items under the toast area can be tapped

#### Scenario: Many different toasts
- **WHEN** four different toasts come one after another
- **THEN** only the last three are shown

### Requirement: CLI-99 The Backup page
The admin part of the dashboard SHALL have a "Backup" item at `/dashboard/admin/backup`: the list of backups (time, size, uploaded) with Download and Restore for each, "Back up now", "Upload a backup", and the last results. Restore SHALL ask the admin to type `RESTORE` and say that everyone, the admin too, must log in again after it.

#### Scenario: The menu
- **WHEN** an admin opens the dashboard
- **THEN** the admin group has "Backup" at `/dashboard/admin/backup`; for anyone else that address is "Not found"

### Requirement: CLI-100 Thin scrollbars shown on hover
On a device with a mouse, every scrollbar SHALL be thin (6px where the browser allows it) and SHALL be clear until the mouse is over the part that scrolls, or the keyboard focus is inside it, like Telegram. A parent under the mouse SHALL NOT show the scrollbars of the parts inside it. A touch screen SHALL keep the system's own scrollbars.

#### Scenario: Mouse over the message list
- **GIVEN** a chat on a computer
- **WHEN** the mouse is over the message list
- **THEN** a thin scrollbar shows at its edge; when the mouse leaves, it is gone

#### Scenario: Phone
- **WHEN** a chat is open on a phone
- **THEN** the scrollbars are the system's own

### Requirement: CLI-101 Persian is a mirror of English
In Persian every public page SHALL be the mirror of the English one: a column narrower than the page SHALL start at the right edge of the page, never in the middle.

#### Scenario: Persian is a mirror
- **GIVEN** the page language is Persian
- **WHEN** `/faq` or `/guide/site` opens on a computer
- **THEN** the title and the cards start at the right edge of the page, where the English page has them at the left edge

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

### Requirement: CLI-103 Display font and the hero cloud
The big titles of the home page (the hero, the section titles and the closing call) SHALL use a display font served by Dalan: a serif for Latin letters and a Naskh for Persian. A soft, still cloud of the title colours (`--rainbow`) SHALL sit behind the hero title, fainter in the light theme. The home page SHALL fit a phone with no sideways scroll.

#### Scenario: Display font from Dalan
- **WHEN** the home page opens in English and in Persian
- **THEN** the hero title is drawn in the display font, and every font file comes from Dalan's own origin

#### Scenario: Phone
- **GIVEN** a phone 360px wide
- **WHEN** the home page opens in Persian or English
- **THEN** there is no sideways scroll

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

### Requirement: CLI-105 The strip of names
The strip of names under the hero SHALL move slowly toward the end side with faded edges. With `prefers-reduced-motion` it SHALL stand still and wrap.

#### Scenario: Reduced motion
- **GIVEN** the system asks for reduced motion
- **WHEN** the home page opens
- **THEN** the strip of names does not move

### Requirement: CLI-106 The live demo
"Try it now" SHALL show a demo drawn in the page (no video): a browser with a small site at `mysite.<sites domain>`, and a terminal that types `dalan http 3000 --name mysite` and the agent's lines. Each page opened in that browser SHALL add one log line (time, GET, path, 200), newest on top. With reduced motion all SHALL be there at once. In Persian the demo SHALL be a mirror.

#### Scenario: A click shows in the log
- **GIVEN** the demo has finished typing
- **WHEN** the visitor opens "Projects" in the demo's browser
- **THEN** the top line of the terminal's log is `GET /projects 200` with the time

#### Scenario: Reduced motion
- **GIVEN** the system asks for reduced motion
- **WHEN** the home page opens
- **THEN** the demo's commands and lines are all there at once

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

### Requirement: CLI-108 Delete a chat from the list
Each row of the Chats list SHALL have a small "Delete chat" button at its end. It SHALL ask first, then call REL-58, take the row off the list and show a toast.

#### Scenario: Delete a chat
- **GIVEN** the Chats list with a bot
- **WHEN** the user presses "Delete chat" on its row and confirms
- **THEN** the client calls `DELETE /api/bots/{bot id}/chat` and the bot is no longer in the list

### Requirement: CLI-109 A plan card is one link
Each product card on the home page SHALL be one link: bots and sites, each to its guide. The cursor SHALL be a hand over all of the card, and a click anywhere on it SHALL do what its button does.

#### Scenario: A click on the picture
- **WHEN** the visitor clicks the picture in the middle of the Sites card
- **THEN** the site guide (`/guide/site`) opens

#### Scenario: The console card
- **WHEN** the products section is read
- **THEN** the console has no such card; its part has one button to `/console` (CLI-201)

### Requirement: CLI-112 The login card after ngrok
The login screen SHALL follow ngrok's login card, its principles only (owner, 2026-11-28): the gate and the name above one bordered card; a label over each box with the same space; a password eye and "Forgot password?"; one solid primary button; "or" on a line; the other ways (CLI-36) as equal full-width outline buttons; a footer row to sign up; language and theme in the top corner at the end side. Fonts stay in the page (rule 7).

#### Scenario: The first card
- **WHEN** a visitor opens the login screen in Persian and in English, on a computer and on a phone
- **THEN** the gate and the name are above the card, the card has one primary button, the labels sit over their boxes with the same space, the three other ways are as wide as the primary button and as tall as each other, and nothing scrolls sideways

#### Scenario: The eye
- **WHEN** the visitor presses the eye in the password box
- **THEN** the password shows and the eye (inside the box, at the end side)'s name says "Hide password"; another press hides it again

#### Scenario: Forgot password and Sign up
- **WHEN** the visitor presses "Forgot password?" (at the end of the password label's line) or the footer row's "Sign up with your mobile number"
- **THEN** the SMS login opens without the footer row, and Back returns to the first card with it

#### Scenario: Theme before the login
- **WHEN** a visitor presses the theme button in the top corner
- **THEN** the page turns dark (or light) and the choice is kept (CLI-35)

#### Scenario: The second factor
- **WHEN** a login needs the code (CLI-92)
- **THEN** the card shows the code box under its label and "Don't ask on this device", with no footer row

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

### Requirement: CLI-113 The client counts the pages it shows
Each time the client shows a page whose address differs from the last one it counted, it SHALL send `POST /api/views` (ADM-23) with no cookie, not wait for it and never show an error for it. The path SHALL be lower case with no query or `#part` and no trailing `/`; a part of only digits SHALL become `:id`; an address the client does not know (CLI-40) SHALL be `/404`.

#### Scenario: Paths
- **WHEN** the client shows `/Guide/`, `/dashboard/admin/users/12`, `/@MofidBot?start=1` and `/nothing-here`
- **THEN** it sends `/guide`, `/dashboard/admin/users/:id`, `/@mofidbot` and `/404`

#### Scenario: The same page again
- **WHEN** the language is switched and the page is drawn again
- **THEN** no new view is sent

### Requirement: CLI-114 Site statistics on the overview
Under its cards, the admin Overview (CLI-82) SHALL show "Site statistics" (ADM-25): a choice of 7, 30 or 90 days; a card each for visitors, page views, new users, new bots, new sites and new demos; a bar chart by day of the chosen card, as inline SVG with no library; and the top pages, each with a bar of its share. Dates are in the page's calendar (CLI-79).

#### Scenario: The cards
- **WHEN** the overview opens
- **THEN** 30 days is chosen, and each card shows the range total big and "Today N · All time M" in grey

#### Scenario: Charting another number
- **GIVEN** the chart shows visitors
- **WHEN** the admin clicks "New users"
- **THEN** that card is marked chosen and the chart shows new users for each day

#### Scenario: Reading the chart
- **WHEN** the pointer is on a day's bar
- **THEN** the day and its number show; a screen reader gets the same as a text summary

#### Scenario: A phone
- **WHEN** the overview is shown at 360px wide
- **THEN** the cards are two in a row, the chart fits the width, and nothing scrolls sideways

### Requirement: CLI-118 One Requests page for the admin
The admin Requests page SHALL show everything that waits for the admin: first the showcase requests (ADM-13, CLI-29) with Approve and Refuse, or "No new showcase requests"; then, only when there is at least one, the builder requests (AUTH-19), which come only while `Identity:AutoBuilder` is off. What is already in the showcase has its own page (CLI-209); each of the two pages SHALL have a button to the other. The overview's Sites card SHALL not be a link, since sites have no admin page.

#### Scenario: No builder requests
- **GIVEN** `Identity:AutoBuilder` is on and one bot asks for the showcase
- **WHEN** the admin opens Requests
- **THEN** it shows that showcase request and no builder part

#### Scenario: Builder requests
- **GIVEN** `Identity:AutoBuilder` is off and a user asked to build
- **WHEN** the admin opens Requests
- **THEN** it shows the showcase part, then "Builder requests" with that user and Approve and Refuse

#### Scenario: Old address
- **WHEN** an admin opens `/dashboard/admin/showcase`
- **THEN** the Showcase page opens, not Requests

### Requirement: CLI-115 The bot's details
A press on the bot's icon or name in the chat header SHALL open a dialog with: the bot's icon, large; its name; `@username` and its status (CLI-19) in grey; the QR code of the bot's link (REL-60) on white; the link `{site}/@username` with a Copy button; and a Share button that opens the device's share sheet with the bot's name and link, only where the device has one (Web Share). Esc, ✕ or a press outside SHALL close it, and a new screen closes it too.

#### Scenario: Open
- **GIVEN** the chat of `@mofidbot`, named `Mofid`, online
- **WHEN** the user presses `Mofid` in the header
- **THEN** a dialog shows `M`, `Mofid`, `@mofidbot · online`, the QR picture of `/api/bots/4/qr` and `https://dalanet.ir/@mofidbot`

#### Scenario: Copy and Share
- **WHEN** the user presses Copy, then Share
- **THEN** the link is copied and "Copied." shows; the share sheet gets `Mofid` and the link

#### Scenario: No share sheet
- **GIVEN** a browser without Web Share
- **THEN** the dialog has no Share button

### Requirement: CLI-116 The message bar lines up
In the chat's message bar, one line of text in the box and every button beside it (commands, attach, keyboard, dictation, send) SHALL have the same height (`--compose-row`, 44px), so the middle of each button is the middle of the box. When the box grows past one line, the buttons SHALL stay their size at its bottom.

#### Scenario: One line
- **WHEN** the chat opens on a phone or a computer, in Persian or English
- **THEN** the middle of the first and the last button is within 1px of the middle of the box

### Requirement: CLI-115 Start funnel on the overview
Under the site statistics (CLI-114), for the same range, the Overview SHALL show "Where users stop" from ADM-26: a row per step with its name, its number, a bar of its share of the joined users, and the drop from the step before. A click on a row (but the last) SHALL list the users stuck at that step (ADM-27), each a link to their page (CLI-93).

#### Scenario: Rows
- **GIVEN** the steps joined 10, phone 5, made 4, connected 2, used 1
- **WHEN** the overview shows them
- **THEN** "connected" shows 2, a bar of 20%, and "−50%" from "made"

#### Scenario: Who is stuck
- **WHEN** the admin clicks "made"
- **THEN** the users who made something but never connected are listed under the funnel, each opening their page

### Requirement: CLI-119 Unproven phone and email in the account
The account screen SHALL show a phone not proven (AUTH-48) in red with "Verify", which sends an SMS code and asks for it (CLI-34), and an email not proven with "Not verified: we sent a link" and "Send the link again". The site screens SHALL say that a site needs a verified mobile number, with the same "Verify". The page `/verify-email` SHALL post the link's token (AUTH-49) and say the result. Texts in Persian and English.

#### Scenario: Red phone
- **GIVEN** a user with `unverified_phone` and no `phone`
- **WHEN** the account screen opens
- **THEN** the number is red with a "Verify" button

### Requirement: CLI-120 Name and national id form
The account screen SHALL have a card with first name, last name and national id (AUTH-47), saved with `PUT /api/account/profile`, its errors in the user's language. It SHALL say why Dalan asks for the national id: for sites, to match the owner of the phone.

#### Scenario: Save
- **WHEN** the user fills the card and saves
- **THEN** a toast says it is saved and the fields keep the values

### Requirement: CLI-121 The sign-up step of the login form
On `name_required` or `signup_required` the code step of the login form SHALL show a sign-up step under the code: name, username, password (with the eye of CLI-112), and an email after an SMS code or a mobile number after an email code. "Log in" then sends the code again with these fields. Each field error SHALL show in the user's language. Texts in Persian and English.

#### Scenario: New number
- **GIVEN** a person who sent the right SMS code for a new number
- **WHEN** the server answers `signup_required`
- **THEN** the form shows name, username, password and email, and the code stays filled

### Requirement: CLI-122 Complete sign-up after GitHub
`/dashboard/profile?signup=1` SHALL show on top a "Complete sign-up" card with username, password and mobile number, saved with `POST /api/account/username`, `POST /api/account/password` and `POST /api/account/phone` (no code, AUTH-52). The card SHALL say that the number is verified later by SMS.

#### Scenario: After GitHub
- **WHEN** a new GitHub user lands on `/dashboard/profile?signup=1`
- **THEN** the card with the three fields is on top

### Requirement: CLI-123 The Google login button
When `google_login` is on, the login card SHALL show a "Log in with Google" button, a link to `/api/auth/google` with an inline mark (nothing loaded from Google), after SMS for a new browser and first for a returning one. Each `google_*` login error SHALL have its own text in Persian and English.

#### Scenario: Off
- **WHEN** `google_login` is off
- **THEN** there is no Google button

### Requirement: CLI-124 An open app takes a new release
The build SHALL write a hash of the built client into `sw.js`, so each client release is a new service worker. The page SHALL ask for an update of the worker each time it becomes visible and when it is back online. When a new worker takes control of a page that had one, the page SHALL load again: at once unless a text field has the focus, else the next time the page is hidden.

#### Scenario: New release
- **GIVEN** an installed app opened before a release
- **WHEN** the person comes back to it after the release
- **THEN** the new worker takes over and the page loads again with the new client

#### Scenario: Typing
- **WHEN** the new worker takes over while the person types in a text field
- **THEN** the page loads again only when it is hidden

### Requirement: CLI-125 Menus open inside the screen
Every drop-down menu (`details.menu`: Documentation, the bell, the user menu) SHALL open inside the screen with an 8px margin, in right-to-left and left-to-right. When its panel would cross an edge, it SHALL move back in; it SHALL never be wider than the screen less 16px. Menu lines SHALL be short: the Documentation menu says "Bot guide", "Site guide", "Login with Dalan" and "For AI (llms.txt)" (Persian "هوش مصنوعی (llms.txt)"), not the long titles of the guide pages.

#### Scenario: Persian phone
- **GIVEN** a 390px wide phone in Persian and the Documentation button left of "New bot"
- **WHEN** the menu opens
- **THEN** its panel starts at 8px or more from the left and ends at 8px or more from the right of the screen

#### Scenario: Short lines
- **WHEN** the Documentation menu of `/bots` is shown in Persian or English
- **THEN** each line is at most 24 characters long

### Requirement: CLI-126 Plain words for beginners
The texts a beginner reads (landing, about, FAQ, plans, what you get, security list, guide steps, empty states of My bots and My apps, the Login with Dalan switch) SHALL use plain words in Persian and English and SHALL NOT explain how Dalan works inside (no "long polling", "getUpdates", "relay", "tunnel", "public IP", "proxy", "agent" and the like). The developer pages (`/llms.txt`, Bot API reference, code samples, the AI prompt) keep their exact words.

#### Scenario: Landing and empty states
- **WHEN** the beginner texts are read in Persian or English
- **THEN** none says "long polling", "getUpdates", "relay", "tunnel", "public IP", "connects out", "outgoing", "proxy", "hash", "rate limit", "proof of work", "Web Push", "subdomain" or "agent"; they say "no server to buy and no modem setup" instead

#### Scenario: Bots and sites
- **WHEN** the hero, the closing call, the page description and the app manifest are read
- **THEN** they name both bots and sites, not bots alone, and do not name the console: a new visitor learns Dalan step by step

### Requirement: CLI-127 The inbox page
`/dashboard/inbox` (Account group) SHALL list every notice of the user, newest first, with "More": unread ones bold, read ones grey. Each notice SHALL have "Mark read" or "Mark unread" and "Delete". The page SHALL have "Mark all read" and "Clear all"; "Clear all" SHALL ask first. Opening a notice's link SHALL mark it read. The page SHALL say when the inbox is empty.

#### Scenario: Mark unread
- **WHEN** the user marks a read notice unread on the page
- **THEN** it is bold again and the bell shows it

#### Scenario: Clear all
- **WHEN** the user taps "Clear all" and confirms
- **THEN** the page shows the empty inbox and the bell shows none

### Requirement: CLI-128 Bot status light
The bot's icon SHALL have a small round light at its bottom right, in both directions: green when the bot is online, orange when it is slow, red when it is offline (REL-33, REL-61). The light's label and title SHALL say it in words. It SHALL be in the chat header (shown after the first status), the chat list, My bots and the bot's page. The chat header, the chat list and My bots SHALL ask again every `status_refresh_seconds` (REL-18) and change only the lights.

#### Scenario: Three colors
- **WHEN** the status is online, online and slow, or offline
- **THEN** the light is green "Online", orange "Slow", or red "Offline"

#### Scenario: Live
- **GIVEN** the chat list shows a green light for `@shop`
- **WHEN** the bot stops and the list asks again after it is offline
- **THEN** its light is red, with no new list drawn

### Requirement: CLI-128 Pages fit the edges of the screen
Every screen SHALL keep its content out of the status bar, notch and home bar with the safe-area insets, in a browser and in the installed app. The top SHALL be 12px under the top inset, the bottom the larger of 12px and the bottom inset. In the installed app on iOS the top SHALL get 16px more, clear of the iOS blur. The `theme-color` SHALL be the page background of the current theme.

#### Scenario: Installed app on an iPhone
- **WHEN** a user opens a bot chat in the app installed from the Home Screen of an iPhone
- **THEN** the header starts below the status bar and its blur, and the composer sits just above the home bar with no extra gap

#### Scenario: A phone without insets
- **WHEN** the page opens on a phone or computer with no notch and no home bar
- **THEN** the page looks as before: 12px at the top and the bottom

#### Scenario: Theme colour
- **WHEN** the user switches to the dark theme
- **THEN** the browser and system bars turn the dark page colour

### Requirement: CLI-129 Kiri in the site guide
The device picker of `/guide/site` (CLI-111) SHALL have Kiri after Docker (owner, 2026-11-29). Kiri SHALL build the same image from Dalan's own `agent.Dockerfile` and run it with the same flags as Docker, with the `kiri` command in place of `docker`. Its note SHALL say to install Kiri first from its own site. Step 4 SHALL say the restart policy keeps it online and its log is `kiri logs dalan`.

#### Scenario: Kiri commands
- **WHEN** a builder picks Kiri in `/guide/site` with the port 8080 and the name `shop`
- **THEN** step 1 is `kiri build -t dalan <site>/agent.Dockerfile`, and step 3 is `kiri run -d --name dalan --restart unless-stopped --network host -v dalan:/data dalan http 8080 --name shop`

### Requirement: CLI-130 Errors say what failed
A failed call SHALL talk about the connection only when the server did not answer. An answer with an error code the page does not know SHALL say that the server could not do it. `backup_not_ready` SHALL tell the admin to run `install.sh` again (ADM-21).

#### Scenario: The server answered
- **WHEN** a call gets 500 with no code, or a code the page does not know
- **THEN** the message says the server could not do it, not "check your connection"

#### Scenario: Backup folder missing
- **WHEN** Back up now gets 503 `backup_not_ready`
- **THEN** the message says to run `deploy/install.sh` again

### Requirement: CLI-131 Cookie notice
Until the person makes a choice on this browser, every screen but a bot's chat (`/@<bot>`) and `/privacy-preferences` SHALL show a small pill at the bottom in the middle: "We use cookies", a gear that opens `/privacy-preferences`, ✕ (Reject: required only) and ✓ (Accept all). The choice SHALL be kept on this browser (`dalan.consent`). The pill SHALL follow the language and theme and fit a phone.

#### Scenario: First visit
- **GIVEN** a browser with no choice kept
- **WHEN** the landing page, a public page, the login screen or the dashboard is shown
- **THEN** the pill shows; it does not show in a bot's chat or on `/privacy-preferences`

#### Scenario: A choice hides it
- **WHEN** the person presses ✕ or ✓
- **THEN** `dalan.consent` is `required` or `all`, and the pill is not shown again on this browser

#### Scenario: A browser that keeps nothing
- **GIVEN** storage that fails (private mode)
- **WHEN** the person presses ✓
- **THEN** the pill hides for this page load and shows again on the next

### Requirement: CLI-132 Privacy preferences page
`/privacy-preferences` SHALL be a public page, linked from the footer, with Reject all and Accept all, a Required group that is always on, and an Optional group. Every cookie or key it names SHALL be one the code really sets, and every cookie of dalanet.ir and key of the client SHALL be named. While Dalan sets nothing optional, the Optional group SHALL say so.

#### Scenario: Only what is used
- **WHEN** the page lists cookies and keys
- **THEN** each is set by the server or the client, none is missing, and no analytics, advertising or tracking item is listed

#### Scenario: Required items open
- **WHEN** Sign-in, Security or Preferences is opened
- **THEN** it shows each cookie or key and what it keeps, in both languages

#### Scenario: Buttons keep the choice
- **WHEN** Accept all is pressed on the page
- **THEN** `dalan.consent` is `all`, a toast says it was saved, and the Optional switch shows on

### Requirement: CLI-135 Icons to pick the system
Wherever a command changes by system (landing install line, `/guide/site` step 1, `/guide/bot` token step), one shared picker SHALL show (owner, 2026-11-29, after ngrok): round icon-only buttons with each system's mark, drawn by the client (rule 7), the name in tooltip and `aria-label`, the chosen one filled; a system with no mark under "…". The visitor's system SHALL be chosen first. The command SHALL be in one round pill with `$` (`>` for PowerShell) and Copy.

#### Scenario: The visitor's system first
- **WHEN** a visitor on Windows opens the landing page
- **THEN** Windows is chosen and the pill shows `> irm <site>/install.ps1 | iex`; on macOS, Linux or an iPhone it is `$ curl -fsSL <site>/install.sh | sh`

#### Scenario: Icons with names
- **WHEN** the picker is drawn
- **THEN** each system is a round button with only its mark, and its name is its tooltip and its accessible name

#### Scenario: Kiri has its mark
- **WHEN** a builder presses the Kiri mark (its leaning face, owner 2026-11-30) in step 1 of `/guide/site`
- **THEN** Kiri is chosen, no "…" is shown, and the pill shows `kiri build -t dalan <site>/agent.Dockerfile`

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

### Requirement: CLI-137 Logos in the strip
Each name in the strip of names (CLI-105) SHALL have its logo before it, drawn in the page in one colour (rule 7: nothing from another host). The strip SHALL name the apps people write bots for (Telegram, WhatsApp, Discord, Signal, Viber, Messenger), GitHub, ChatGPT and Claude, besides languages and frameworks. No words SHALL stand above the strip (owner, 2026-11-29); its label is only its accessible name.

#### Scenario: Every name has a logo
- **WHEN** the landing page is drawn
- **THEN** every name of the strip has an inline SVG logo, the names include Telegram, WhatsApp, GitHub, ChatGPT and Claude, and no text stands above the logos

### Requirement: CLI-138 The big pills light up
The hero call and the closing call SHALL get brighter under the mouse or keyboard focus, with a wider coloured glow, like ngrok's (owner, 2026-11-29). With `prefers-reduced-motion` they SHALL not move.

#### Scenario: Mouse over
- **WHEN** the mouse is over "Get started (free)"
- **THEN** the pill is brighter and its glow is wider

### Requirement: CLI-139 Passkey switch in My apps
The login card of each site in My apps SHALL have the switch "Only me, with my passkey" (SITE-29). Turning it on SHALL turn off "Visitors log in with Dalan first", and the other way round. The note SHALL say that the owner adds a passkey on each device with "Add this device" on the site's login page or the button of CLI-142; `dalan passkey link` stays for the terminal.

#### Scenario: The switch
- **WHEN** the owner turns on "Only me, with my passkey" for `vault`
- **THEN** the page calls `PUT /api/sites/{id}/login` with mode `passkey`, and the Dalan login switch shows off

### Requirement: CLI-140 An app's own page
`/dashboard/apps/<name>` SHALL be the page of the builder's app `<name>`, with Back to My apps and five cards: the app (address link, online or offline refreshed every 10 seconds, `dalan http 3000 --name <name>` with Copy), its requests (CLI-156), "Run it" (CLI-150), Login with Dalan for this app only (CLI-97, CLI-139), and Delete. A name that is not the builder's app SHALL say so, with a way back. A non-builder sees My apps (CLI-23).

#### Scenario: Open an app
- **GIVEN** the builder's app `shop` is online
- **WHEN** they open `/dashboard/apps/shop`
- **THEN** the page shows `shop`, its address, "Online", the start command with Copy, its requests, "Run it", and the Login with Dalan switches of `shop` only

#### Scenario: Delete
- **WHEN** the builder presses Delete on `shop` and confirms
- **THEN** the site is deleted, a toast says so, and My apps opens without `shop`

#### Scenario: Not an app of theirs
- **WHEN** a builder opens `/dashboard/apps/other`
- **THEN** the page says the app is not in their apps, with a button back to My apps

### Requirement: CLI-141 Delete and keep on the Backup page
Each row of the Backup page SHALL have Delete, which asks first; a row that waits for delete SHALL say "Deleting…" and have no buttons. A "Daily backup" card SHALL say that a backup is made every day and let the admin keep the newest N backups or the backups of the last D days, and save it; with no choice yet it SHALL say the server's start value (`BACKUP_KEEP_DAYS`, 14 days) is used.

#### Scenario: Delete
- **WHEN** the admin presses Delete on a backup and says yes
- **THEN** the page asks the server to delete it and shows the row as "Deleting…"

### Requirement: CLI-142 Add a passkey on this device from My apps
The login card of a site in mode `passkey` in My apps SHALL have the button "Add a device". It SHALL open the site's device page (SITE-61) in a new tab: a browser with the passkey shows the QR there; a browser without it logs in first, and only an owner with no passkey yet may log in with Dalan there (SITE-60).

#### Scenario: The button
- **GIVEN** `vault` is in mode `passkey`
- **WHEN** the owner taps "Add a device" for `vault`
- **THEN** `<vault address>/.dalan/passkey/device` opens in a new tab

### Requirement: CLI-143 Dalan asks in its own box
The client SHALL never use the browser's `confirm()`, `alert()` or `prompt()`. Every question before a step with no way back, and a bot's `show_alert` text, SHALL show in Dalan's own modal box (docs/UI.md). A question SHALL have Cancel, with the focus, and the step's own word, red when it removes something.

#### Scenario: New token
- **WHEN** the builder presses "New token" on a bot's own page (`/bots/<username>`)
- **THEN** Dalan's own box asks "With a new token the old one stops at once. Go on?" with Cancel and "New token"
- **AND** the browser's "dalanet.ir says" box never shows

#### Scenario: Cancel sends nothing
- **GIVEN** the box asks before a key is deleted
- **WHEN** the user presses Cancel, presses Esc or presses outside the box
- **THEN** the box closes and the key stays

#### Scenario: A bot's alert
- **WHEN** a bot answers a button press with `show_alert` and a text
- **THEN** the text shows in Dalan's own box with Close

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

### Requirement: CLI-145 Changelog
`/changelog` SHALL be a public page linked in every public footer. The client build SHALL write `changelog.json` from the first-parent history of main, by no person or AI: one entry per release of revision 0 (OPS-17), newest first, with version, time, title and pull request. A docs-only commit and a console release SHALL have no entry, but SHALL count in the version numbers. A fix SHALL get a "Fix" tag. The file SHALL NOT be in the service worker's hash (CLI-124).

#### Scenario: A release
- **GIVEN** VERSION holds main `1` and main has 88 code commits since main 1 began
- **WHEN** the newest commit is built
- **THEN** the first entry is `v1.88.0 / 2026-11-30 19:26` with its title, the same version as `/health`

#### Scenario: A docs-only commit
- **GIVEN** the release `v1.88.0`
- **WHEN** a commit that changes only `openspec/` is built (`v1.88.1`)
- **THEN** the changelog has no entry for it, and the first entry is still `v1.88.0`

#### Scenario: Before any VERSION
- **WHEN** the 7th code commit of main, older than VERSION, is listed
- **THEN** its version is `v0.7.0`

#### Scenario: How an entry looks
- **WHEN** the page shows an entry, in Persian or in English
- **THEN** it reads `<version> / <yyyy-MM-dd HH:mm in Tehran>` with the title under it, left to right, Latin digits

#### Scenario: A fix
- **WHEN** a commit's title is "Fix bot icon editor: picture blocked by the CSP (#198)"
- **THEN** its entry shows the title with `(#198)` and a "Fix" tag
- **AND** only these words in a title make a fix: fix, fixes, fixed, fixing, bug, bugs, broken, no longer, crash, crashes, revert, reverts, hotfix, regression

#### Scenario: A title names Iran
- **WHEN** a commit's title is "Milestone 11: Iran server setup"
- **THEN** its entry says "Milestone 11: the country server setup" (CLI-41)

#### Scenario: An old merge commit
- **WHEN** a commit's title is "Merge pull request #9 from <user>/<branch>" and its body starts with "Record real client addresses"
- **THEN** its entry shows "Record real client addresses" with `(#9)`, never the branch

#### Scenario: Private names
- **WHEN** a title names the owner's account or the AI helper ("bezzad", "Claude", "Claude Code", "CLAUDE.md")
- **THEN** the entry says "the owner", "AI", "the AI tool" or "project rules" instead

#### Scenario: No code history
- **GIVEN** a copy of the code without its history
- **WHEN** it is built
- **THEN** the list is empty and the page says so

#### Scenario: Footer link
- **WHEN** a public page is drawn, in Persian or in English
- **THEN** the Resources column of its footer links `/changelog`

#### Scenario: A server-only release
- **GIVEN** a commit that changes only server code
- **WHEN** it is built
- **THEN** `changelog.json` has a new entry, but the service worker's hash does not change and no open app reloads

#### Scenario: A console release
- **GIVEN** the release `v1.88.0`; a console release is a commit that changes the console's code (`agent/Dalan.Agent/Console/`, `agent/Dalan.Console/`, `tests/console/`, `tests/Dalan.Console.Tests/`; not their `.md` files) and nothing else but tests and docs, or a pull request on the fixed list of older console releases in `client/src/changelog.ts`
- **WHEN** the next commit changes only `agent/Dalan.Agent/Console/` and its tests (`v1.89.0`), and the one after it changes the site (`v1.90.0`)
- **THEN** the changelog lists `v1.90.0` and `v1.88.0`, not `v1.89.0`

#### Scenario: The console and something else
- **WHEN** a commit changes the console and also the site, the Bot API or the agent outside the console
- **THEN** it has its entry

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

### Requirement: CLI-147 The guides pick or make a bot or a site
Step 2 of the bot guide and step 3 of the site guide SHALL list the builder's bots (sites) with icon, name, `@username` or address and online light, then "New bot" ("New app"), none chosen; with none, the form at once. "New bot" opens the form; the made bot joins the list, chosen. A chosen bot gets "Replace token" (CLI-144). `?bot=` or `?site=` SHALL choose one. A press SHALL never move the page, and no list has a "Choose…" item (owner, 2026-12-01).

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

#### Scenario: The waiting box follows a new choice
- **GIVEN** a builder with the online bot `mofidbot` and the offline bot `eli_bot`, and the waiting box says `@mofidbot` is online
- **WHEN** they choose `@eli_bot`
- **THEN** the waiting box waits for `@eli_bot` and never shows `@mofidbot`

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
`/guide/bot` and `/guide/site` SHALL have a switch above the steps, "Step by step" and "With AI" (`?mode=ai`); the token, key and choice stay when it changes. With AI SHALL have three steps: pick or make (CLI-147); the token line (`DALAN_KEY` for a site) and a ready prompt with Copy; the waiting box. The prompt SHALL name the bot or site address, ADM-15 addresses and `/llms.txt`, say the secret is in `BOT_TOKEN` (`DALAN_KEY`), and never hold it (CLI-30).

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

### Requirement: CLI-154 The private switch
A bot's page (CLI-49) SHALL have a "Private" switch (REL-64) with one line under it: "Only you can find and chat with this bot." Turning it on SHALL ask first, saying that other people's chats with the bot stop and it leaves the showcase; turning it off SHALL not ask. While it is on, the showcase part SHALL say a private bot is not listed and SHALL have no ask button.

#### Scenario: Turn on
- **WHEN** the builder turns on "Private" and confirms
- **THEN** the switch is on and the showcase part says a private bot is not listed

#### Scenario: Cancel
- **WHEN** the builder turns on "Private" and cancels
- **THEN** nothing is sent and the switch stays off

### Requirement: CLI-155 The linked app of a bot
A bot's page (CLI-49) SHALL have a "Linked app" choice (REL-65): "None" and each of the builder's sites by name, with the bot's link chosen; a change SHALL be saved at once with a toast. With no site, it SHALL say so and link to "My apps".

#### Scenario: Choose
- **GIVEN** the builder owns the sites `homepc` and `shop`
- **WHEN** they choose `homepc` for a bot
- **THEN** the link is saved and a toast says so

#### Scenario: No site
- **WHEN** a builder with no site opens a bot's page
- **THEN** the choice says there is no app yet and links to My apps

### Requirement: CLI-153 The console icon only for the owner
The chat header SHALL show the Console app's own icon (a round button labelled "Console", after the bell and before the user menu) for the builder's own bot: the `console_url` of REL-67, else the builder's console site (login mode passkey, CLI-164). A press SHALL open it in a new page (`noopener`). Otherwise there SHALL be no icon.

#### Scenario: Owner
- **GIVEN** the found bot has `console_url` `https://homepc.dalans.ir`
- **WHEN** the chat opens
- **THEN** the header has the Console icon after the bell and before the user menu, which opens that address

#### Scenario: Owner's bot with no link
- **GIVEN** the found bot has no `console_url`, is the builder's own, and the builder has a console site
- **WHEN** the chat opens
- **THEN** the header has the Console icon, which opens the console site

#### Scenario: Anyone else
- **WHEN** the found bot has no `console_url` and is not the builder's bot, or the builder has no console site
- **THEN** the header has no console icon

### Requirement: CLI-156 A site's requests on its own page
The live traffic table of the site guide (CLI-111, SITE-27) SHALL show only the newest 10 requests, newest on top, and, once the guide follows one of the builder's sites, an "All requests" button (not a text link) that opens that app's page. The app's page (CLI-140) SHALL have a "Requests" card with the same table a page of 20 at a time (SITE-45), with "Newer" and "Older" buttons; only the newest page is live. A request SHALL show once, however often the table asks again.

#### Scenario: The guide shows 10
- **GIVEN** the builder's site `mysite` has 25 kept requests, the newest `/hello`
- **WHEN** they choose `mysite` in the site guide
- **THEN** step 5 shows 10 rows, `/hello` on top, and an "All requests" button

#### Scenario: All on the app's page
- **WHEN** they press "All requests"
- **THEN** `/dashboard/apps/mysite` opens and its Requests card shows the newest 20, each once, `/hello` on top
- **WHEN** they press "Older", then "Newer"
- **THEN** the card shows the oldest 5, then the newest 20 again

### Requirement: CLI-158 Agent updates in the admin overview
The admin overview SHALL list each agent version and channel with its tries, successes, failure rate and state (offered or halted), newest first, and a halted version SHALL have a Start again button (ADM-31).

#### Scenario: A halted version
- **GIVEN** 1.130.0 stable has 20 tries, 18 successes, and is halted
- **WHEN** an admin opens the overview
- **THEN** its row shows 20, 18, 10% and Halted, with Start again

### Requirement: CLI-159 The beta switch and Make public
The Access keys section SHALL have a switch "Receive beta versions of the agent" that saves at once. On the admin overview, a version that is not public SHALL have a "Make public" button (ADM-32).

#### Scenario: Turn on beta
- **WHEN** a builder turns the switch on
- **THEN** it is saved, and their agent gets the next release before everyone else

### Requirement: CLI-157 "My domain" on an app's page
An app's page (CLI-140) SHALL have a "My domain" card: each host with its state (waiting, active, failed with the reason in plain words) and Remove (asks first); a waiting or failed host also shows its records with Copy, Check and a link to `/guide/domain?site=<name>&domain=<host>`; then the field to add one. It SHALL say that the passkey mode works only on the Dalan address. Persian and English.

#### Scenario: Waiting host
- **GIVEN** the app `shop` has the waiting host `www.example.ir`
- **WHEN** the owner opens the app's page
- **THEN** the card shows CNAME `www` to `shop.<sites domain>` and TXT `_dalan.www` with the token, each with Copy, and a link to the guide

#### Scenario: Active host
- **WHEN** the host is active
- **THEN** its row shows "Active" and a link to `https://www.example.ir`, and no records

### Requirement: CLI-161 The domain guide
`/guide/domain?site=<name>&domain=<host>` SHALL be a setup flow (CLI-111) for a builder: open the DNS panel, the pointer record, the TXT record, the CDN off, then a live box. The box SHALL check by itself (5 seconds, slower up to 60, only while the tab is visible, plus "Check now") and show TXT, pointer and HTTPS each with its own state; all done shows "Your domain is active" and the link. Without a domain or app it asks for them first.

#### Scenario: Live checks
- **GIVEN** the TXT is in DNS but the pointer is not
- **WHEN** the guide is open
- **THEN** "TXT record found" has a tick and "Domain points to Dalan" still waits, with the reason

#### Scenario: All done
- **WHEN** the three parts pass
- **THEN** the box turns green with "Your domain is active" and a link to `https://www.example.ir`

### Requirement: CLI-160 The revoke page
`/revoke` SHALL be a page for everyone, logged in or not. It SHALL read the token from the address after `#` (never sent in a request line or a log), ask once with a button "End all sessions", post it to `POST /api/auth/revoke`, and say how many sessions ended. A bad link says so.

#### Scenario: Revoke
- **WHEN** the owner opens `/revoke#<token>` and presses the button
- **THEN** the page posts the token and shows how many sessions ended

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

### Requirement: CLI-163 A waiting box that was hidden
The waiting box (CLI-111) SHALL ask at once when it comes back on the page after it was hidden, so a bot or app that is already online shows its tick as soon as it is chosen, however long the page was open before.

#### Scenario: Chosen late
- **GIVEN** the bot guide open for more than 10 seconds, and an online bot
- **WHEN** the builder chooses the bot
- **THEN** the box shows the tick and "is online" within a few seconds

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

### Requirement: CLI-170 Every link is a button
Every `<a>` of the web app and the public pages SHALL be a link button (a variant of `docs/UI.md` "Buttons and links") or a listed part (`a.nav`, `a.item`, `a.line`, `a.row-open`, `a.card`, `a.home`, `a.round`). Nothing SHALL be underlined but a bot's own message text (CLI-54), and no button SHALL look like text.

#### Scenario: A new bare link
- **GIVEN** a change that adds `h("a", { href: "/apps" }, "My apps")`
- **WHEN** CI runs the client tests
- **THEN** the test fails and names the file and line

#### Scenario: A link inside a sentence
- **GIVEN** a card that says "Put the token in your bot's code" and points to the guide
- **WHEN** it is drawn
- **THEN** the sentence ends, and the guide is a button after it

#### Scenario: Another site
- **GIVEN** an online app `mysite`
- **WHEN** its page shows the address
- **THEN** it is a small plain button with `https://mysite.<sites domain>` left to right and the ↗ glyph, opening a new tab

### Requirement: CLI-171 Back is one button
Back SHALL be `backButton()`: a plain button (small in a title row) with an arrow to the start side, mirrored in Persian, and the word. A page SHALL NOT write "‹ Back" or a text-only Back. `docs/UI.md` and `CLAUDE.md` SHALL hold the rule, so every session reads it.

#### Scenario: Dashboard on a phone
- **GIVEN** a phone 360px wide on `/dashboard/notifications`
- **WHEN** the page opens
- **THEN** it starts with the Back button "Dashboard" (arrow and word), not a green text link

### Requirement: CLI-172 The login screen shows an error only when there is one
The login screen SHALL show an error text only for a real text key. A button that opens the login (a guide's "Log in", the landing page) SHALL NOT pass its click event as an error. After the login the person SHALL be back on the page they came from (CLI-63).

#### Scenario: Log in from a guide
- **GIVEN** a visitor, not logged in, on `/guide/bot` step 2
- **WHEN** they press "Log in"
- **THEN** the login screen shows no error, and after the login the guide opens at the same address

#### Scenario: A return address that leaves the site
- **GIVEN** `?next=//evil.example`
- **WHEN** the login finishes
- **THEN** the address is ignored (CLI-63)

### Requirement: CLI-175 Canonical shared UI styles

The client and embedded console SHALL use the same source for shared tokens and basic control styles. Standalone site pages SHALL embed their shared tokens locally.

#### Scenario: Self-contained rendering

- **WHEN** the client, console or gate renders
- **THEN** the browser can resolve its canonical tokens without fetching resources from another host

#### Scenario: Repository instructions for UI contributors

- **WHEN** a contributor or coding agent changes a product UI surface
- **THEN** the repository instructions require the canonical UI guide, Claude Code imports it from the root instructions, and any necessary exception is documented for review

### Requirement: CLI-176 Development gallery

The host SHALL expose /design-system only in Development. The gallery SHALL use production primitives and support both themes and languages without business-data requests.

#### Scenario: Developer checks variants

- **WHEN** the developer opens the gallery and switches theme and language
- **THEN** the production variants render with the chosen theme and direction

#### Scenario: Production request or cached navigation

- **WHEN** /design-system is requested outside Development or through the offline service worker
- **THEN** no gallery document is served

### Requirement: CLI-177 Who wrote a contact message

In admin Messages, a conversation with a linked user SHALL show a small button marked "User #<id>" opening `/dashboard/admin/users/<id>`. A visitor conversation SHALL be labelled as such. The reply composer SHALL send inside the open conversation.

#### Scenario: From a user
- **WHEN** the admin opens a conversation with `user_id` 11
- **THEN** the card links to `/dashboard/admin/users/11` and the reply opens a composer inside the page

#### Scenario: From a visitor
- **WHEN** the admin opens a guest conversation with no linked account
- **THEN** the sender is labelled as a visitor and the same composer is available

### Requirement: CLI-179 Tables in messages
The client SHALL draw a `table` entity (REL-68) as a real table, row 0 as header, each cell drawn with CLI-54. A cell SHALL take its own text's direction; a cell with no letters SHALL stay left-to-right. A column's `align` SHALL set its alignment. A wide table SHALL scroll sideways inside the message, never the page. Colours SHALL come from `docs/UI.md`, with 4.5:1 text contrast in both themes.

#### Scenario: A Persian column
- **GIVEN** a table with the header "نام | ساعت" and the row "علی | 12:30"
- **WHEN** the message is drawn
- **THEN** it is a `table` with a `th` "نام" drawn right-to-left and a `td` "12:30" drawn left-to-right

#### Scenario: Narrow screen
- **GIVEN** a table of 8 wide columns on a 360 px wide screen
- **WHEN** the message is drawn
- **THEN** the table scrolls sideways inside its bubble and the page has no sideways scroll

#### Scenario: Contrast
- **WHEN** a table is drawn in the light and in the dark theme
- **THEN** the header and cell text have at least 4.5:1 contrast with their background

#### Scenario: Markup stays text in a cell
- **GIVEN** a cell with the text `<img src=x>`
- **WHEN** the message is drawn
- **THEN** the cell shows those characters and no image element exists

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

### Requirement: CLI-181 My consoles
The user menu SHALL have "My consoles" (glyph `terminal`) after "My apps" only when the user has a console site (a site in mode `passkey`, CLI-164). It opens `/consoles`: each console with its light and "online" or "offline", its name and address, the buttons "Open console" and "Add a device" (the device page of SITE-61, in a new tab), and, when the site is not locked (SITE-62), a note with the command `dalan console setup`. With no console, `/consoles` shows the console guide's start.

#### Scenario: A phone owner on a desktop
- **GIVEN** the user has the console `terminal` and logs in to Dalan on a desktop
- **WHEN** the user opens the user menu
- **THEN** it has "My consoles"; `/consoles` shows `terminal` with "Open console" and "Add a device"

#### Scenario: No console
- **WHEN** a user with no site in mode `passkey` opens the user menu
- **THEN** it has only "My bots", "Chats" and "My apps" in its first group

### Requirement: CLI-182 The console guide teaches a new device
The console guide (CLI-162) SHALL have, after the console is open, the step of the phone and other devices: a passkey stays on the device that made it; for another phone or computer, open the console on a device with the passkey, Settings > Devices > "Add a device", and scan the QR (it works 5 minutes once); or on the computer run `dalan passkey link` (it asks for the sudo password).

#### Scenario: The steps
- **WHEN** a person opens `/guide/console`
- **THEN** the device step has Settings > Devices > "Add a device", the command `dalan passkey link` and its picture

### Requirement: CLI-183 My bots tells a builder about the console
My bots (CLI-24) SHALL show a builder who has no console site a card "Console" with one short line of what it does (AI chat and the terminal of your computer from your phone, one chat per project, only you with your passkey) and the button "Install console" to `/guide/console`. A builder with a console does not see it.

#### Scenario: A builder with bots and no console
- **WHEN** they open My bots
- **THEN** the card and "Install console" are there; after a console exists, they are gone

### Requirement: CLI-184 Alignment on the site
Every page SHALL follow docs/UI.md "Alignment": rows of one list share both edges, the header's round tools have one
size and one centre line with equal gaps, and RTL is the mirror of LTR. A browser test SHALL measure the site header
and the dashboard's list rows in both languages and fail on a misalignment over 1 px.

#### Scenario: Header tools
- **GIVEN** the home page in Persian and in English
- **WHEN** the alignment test runs
- **THEN** the language and theme buttons have the same size and centre line, and the test passes

### Requirement: CLI-151 The bot is answering
On an `action` event (LIVE-11) for the open chat, the chat header SHALL show the action in words under the bot's name, with three moving dots (still with reduced motion), in the user's language: "typing", "sending a photo", "sending a video", "sending a voice message", "sending a file", "recording a voice message", "recording a video". It SHALL go after the event's `seconds`, or at once when a message of that bot arrives. A new action SHALL replace it and start the time again.

#### Scenario: Typing
- **GIVEN** the chat of `@mofidbot` is open in English
- **WHEN** an `action` event "typing" with `seconds` 5 arrives for that bot
- **THEN** the header shows "typing" with moving dots under the bot's name

#### Scenario: Gone after the time
- **GIVEN** the header shows "typing"
- **WHEN** 5 seconds pass with no new action
- **THEN** the line is gone

#### Scenario: Gone with the answer
- **GIVEN** the header shows "typing"
- **WHEN** the bot's message arrives
- **THEN** the line is gone at once

#### Scenario: Persian
- **WHEN** an `action` event "upload_document" arrives in Persian
- **THEN** the line reads "در حال ارسال فایل"

### Requirement: CLI-152 Ticks on the user's messages
The time line of a user message SHALL end with one tick when it has neither `received` nor `not_delivered` (saved on the server), and with two ticks when it has `received` (the bot got it, REL-63). A message with `not_delivered` SHALL show the "not delivered" mark (CLI-20) and no tick. A bot message SHALL have no tick. Each tick mark SHALL have a text for screen readers: "sent" or "received by the bot".

#### Scenario: Sent
- **WHEN** a user message with no `received` and no `not_delivered` is drawn
- **THEN** its time line ends with one tick, labelled "sent"

#### Scenario: Bot got it
- **GIVEN** a user message with one tick
- **WHEN** a `message` event brings it with `received` true
- **THEN** its time line ends with two ticks, labelled "received by the bot"

#### Scenario: Not delivered
- **WHEN** a user message with `not_delivered` true is drawn
- **THEN** its time line ends with the "not delivered" mark and has no tick

### Requirement: CLI-174 Note and status boxes have room and a small button after the sentence
A box that warns, explains or shows a live status (`.waiting`, `.console-have`, `.card.problems`) SHALL keep at least 5px from every element that is neither inside it nor around it, on a computer and on a phone, in both languages. Its sentence SHALL be whole, and its one action SHALL be a small (32px) button after the sentence, never inside it: at the end side on a computer, under the text on a phone. `docs/UI.md` "Note and status boxes" SHALL hold the rule.

#### Scenario: A console that is on
- **GIVEN** a builder whose console "terminal" is online, on an iPhone
- **WHEN** `/guide/console` opens
- **THEN** the box says the console is "terminal" and that it is on now, the small "Open console" button is under the sentence, and the box is at least 5px above the number of step 1

#### Scenario: A new box that touches
- **GIVEN** a change that puts a status box right on a step number
- **WHEN** CI runs the browser tests
- **THEN** `boxes.spec.ts` fails and names the box and what it touches

### Requirement: CLI-185 Every button can be read
The words of every button and link button SHALL have a contrast of at least 4.5:1 against the colour behind them, on every page, in both themes and both languages. A primary link button on a public page SHALL keep its green background.

#### Scenario: Get started on the guide, dark theme
- **GIVEN** the guide `/guide` in the dark theme on a phone
- **WHEN** it opens
- **THEN** "Get started" is dark words on a green button, readable

#### Scenario: A change that clears a button's background
- **GIVEN** a rule that makes a primary button transparent
- **WHEN** CI runs the browser tests
- **THEN** `contrast.spec.ts` fails and names the button and its ratio

### Requirement: CLI-186 The kept return address is for one round trip
The address kept in `dalan.next` (CLI-63) SHALL hold the path and the time it ends, `next_seconds` (AUTH-16) after it was kept. The client SHALL take it once and clear it at the same time; an ended one SHALL be ignored and cleared. A logout, a login error that comes back from GitHub or Google, and a finished login SHALL clear it, so an old address never steers a later login.

#### Scenario: Ended
- **GIVEN** `/@weather_bot` was kept longer ago than `next_seconds`
- **WHEN** the person logs in from `/`
- **THEN** the screen is `/` and `dalan.next` is empty

#### Scenario: Once
- **GIVEN** `/guide/site` was kept
- **WHEN** it is taken twice
- **THEN** the first gives `/guide/site` and the second nothing

#### Scenario: Logout
- **GIVEN** an address is kept
- **WHEN** the person logs out
- **THEN** `dalan.next` is empty

#### Scenario: Error back from GitHub
- **GIVEN** an address is kept and GitHub sends back `/?login_error=...`
- **WHEN** the login screen shows the error
- **THEN** `dalan.next` is empty

### Requirement: CLI-187 Login with Passkey on a bot's page
Every bot's page SHALL have a "Login with Passkey" switch (REL-69) with a grey line. It SHALL be disabled on a public
bot (CLI-154) and with no `passkey_site`. On or off SHALL go to the check on the console site (SITE-64) and come back;
off asks first. The page SHALL take the return code out of the address at once and use it once; a redirect from the
old bot page (CLI-81) SHALL keep it. The switch SHALL show the saved state, also after a reload.

#### Scenario: The switch and its line
- **GIVEN** a private bot and a console site with a passkey
- **WHEN** the owner opens the bot's page
- **THEN** the switch has the grey line "The chat opens only after your passkey, not with a normal login."

#### Scenario: No console site
- **GIVEN** a private bot whose owner has no site in mode passkey
- **WHEN** the owner opens the bot's page
- **THEN** the switch is disabled with "First make a console site with a passkey." and a Console guide button

#### Scenario: Turning it on
- **GIVEN** a private bot and a console site with a passkey
- **WHEN** the owner turns the switch on and confirms on the console site
- **THEN** the page comes back with the switch on and the recovery codes once

#### Scenario: Made private on the page
- **GIVEN** a public bot and a console site with a passkey
- **WHEN** the owner turns Private on, on the bot's page
- **THEN** the page takes the whole bot from the answer (`passkey_site` too), and the Passkey card shows at once with
  the switch enabled, with no reload

#### Scenario: A public bot
- **GIVEN** a public bot
- **WHEN** the owner opens the bot's page
- **THEN** the Passkey card shows the switch off and disabled, with "First make the bot private."

#### Scenario: Reload after enabling
- **WHEN** the owner reloads after a successful return and save
- **THEN** the switch remains on, with no second save and no recovery codes on the reloaded page

#### Scenario: Cancelled or failed activation
- **GIVEN** the switch is off
- **WHEN** the owner cancels the check or the server rejects the code
- **THEN** the switch stays off on return and reload, and no recovery codes appear

#### Scenario: A check started with the old bot address
- **GIVEN** the owner started activation on a private bot
- **WHEN** the console returns to `/bots/<username>` with a valid code in the fragment
- **THEN** the dashboard keeps the query, removes the code from the address and uses it for one save
- **AND** the switch is on after the save and after a reload

### Requirement: CLI-188 A locked chat
When find answers `passkey_required` (REL-70), the chat SHALL show the bot's icon and name in the header and one card in
place of the messages: "This bot opens with your passkey." and a primary "Confirm with passkey" button that goes to the
check (SITE-64) and comes back to the chat, which then loads. A code in the address (`#passkey=`) SHALL be removed at
once and sent to unlock.

#### Scenario: Open a locked chat
- **GIVEN** a bot with the switch on and a browser with no check
- **WHEN** the owner opens `/@<bot>` and presses "Confirm with passkey", then confirms on the console site
- **THEN** the chat opens with its messages, and the address has no code

### Requirement: CLI-189 Recovery codes and a public bot
After turning the switch on, the recovery codes (REL-71) SHALL show once in two columns with Copy, Download and Done
(as CLI-92). "Lost your passkey?" SHALL open a field for a recovery code that turns the switch off. Turning "Private" off
while the switch is on SHALL ask first, saying the passkey goes off too, then do the check.

#### Scenario: Recovery code
- **GIVEN** a bot with the switch on
- **WHEN** the owner presses "Lost your passkey?" and sends a recovery code
- **THEN** the switch is off, with a toast

### Requirement: CLI-193 Rules a developer can read
The rules form (CLI-190) SHALL show each account requirement with its exact claim value ("Verified email — `VERIFIED_EMAIL`") and offer the ID token algorithm: RS256 (recommended) or ES256. With the `email` scope and a requirement without a verified email, it SHALL recommend "Verified email" with a button that picks it. The form SHALL name `dalan_account` (AUTH-75).

#### Scenario: Claim values
- **WHEN** the owner opens the rules of an app in English and in Persian
- **THEN** each account choice shows its `VERIFIED_…` value left to right, and the preview shows the policy claim with the chosen value

#### Scenario: The recommendation
- **GIVEN** an app with the `email` scope and `VERIFIED_PHONE`
- **WHEN** the owner opens its rules
- **THEN** a note recommends a verified email, and the button adds it without dropping the verified phone or saving

### Requirement: CLI-194 Quick start for Sign in with Dalan
`/guide/login` SHALL start its reference with a quick start in both languages: register, an env block to copy, the exact callback rules, recommended rules for email login, a six-step test checklist, a symptom → cause → fix table, and setups for PocketBase, Auth.js, a Node.js server (openid-client) and Python (Authlib). It SHALL say the secret is only for server-to-server calls, never in a browser or a static build. `/llms.txt` SHALL hold the same.

#### Scenario: The quick start
- **WHEN** a reader opens `/guide/login#quick-start` in English and in Persian
- **THEN** it has the env block with the real issuer, the callback rules, the checklist, the symptom table and the four setups, and no real secret

### Requirement: CLI-195 A command goes on its own line under its sentence
A note box that holds a command (docs/UI.md "Note and status boxes") SHALL show the sentence first and the command on its own line under it, as wide as the box (`command()`). A long command SHALL scroll inside its dark box and never share the line with the sentence.

#### Scenario: A phone at 360px
- **GIVEN** a console that is not locked to its computer
- **WHEN** My consoles is open at 320px or 360px, in either language and either theme
- **THEN** the command is under the sentence, as wide as the box, readable, and the page does not scroll sideways

### Requirement: CLI-196 My consoles is one tidy card
My consoles (CLI-181) SHALL show each console's state as the status badge (`.badge.ok` "Online", `.badge.off` "Offline"), the "Add a device" help once for the page and not under every console, rows that share both edges, and no empty gap above the first row. Its lock note (SITE-62) is the box of CLI-195.

#### Scenario: Two consoles
- **WHEN** the user has two consoles
- **THEN** each state is a badge, the "Add a device" help appears once, and the first row follows the help without a gap

### Requirement: CLI-197 Public site previews in the showcase
The sites of ADM-36 SHALL share a “Sites” / “سایت‌ها” heading and games a “Games” / “بازی‌ها” one, apart from bots and sign-in apps, in the server's order. A card SHALL show only a picture of the public home page from Dalan's own address with size and alt text, the name, a short line and one external button (new tab, no opener): a site shows its address without `https://`, a game “Play” / «شروع بازی». Cards SHALL have no labels, badges or hosting claims, and draw every text as text.

#### Scenario: Two sites with different hosts
- **WHEN** a visitor opens the showcase in Persian or English in either theme
- **THEN** Levelwise and Hubertus Pilates appear as equal cards in the same Sites section with no labels or badges
- **AND** the cards share edges on a phone, fit at 320px without sideways scrolling and align side by side on desktop

#### Scenario: A game
- **WHEN** a visitor opens the showcase
- **THEN** Valorians appears under Games with the same card as a site, and its button opens `https://valorians.ir` with no referrer or opener

#### Scenario: No eligible previews
- **WHEN** there is no entry of a kind
- **THEN** that section is absent and bots and valid sign-in integrations remain available

### Requirement: CLI-198 Product pictures of the console
The pictures of Dalan Console on the site SHALL be taken from the real console and Dalan pages with made-up data, in CI, in both languages and both themes. `client/public/console-shots/shots.json` SHALL name each one with its size and alt text; each file SHALL be a local WebP of exactly that size. All together SHALL stay under 5 MB, and one under 200 KB. A passkey page (SITE-75) SHALL be in the picture's language only. They SHALL show no real person, account, address or project.

#### Scenario: Files and list agree
- **WHEN** the client tests read the folder
- **THEN** each name in the list has its four files (`en`, `fa`, `light`, `dark`) with the size in the list, and there is no other picture

#### Scenario: Alt texts
- **WHEN** the alt texts are read
- **THEN** each picture has one in Persian and one in English, with no full stop, no "VPN" and no name of the country in English

#### Scenario: Taken again
- **WHEN** a pull request changes the console's page, a passkey page or its texts, or the demo data
- **THEN** the `ui-test` workflow makes the pictures again by itself and gives them as the artifact `console-shots`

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
The home page SHALL show Dalan Console once, as the third product: a part inside the products section (`#plans`), right after the cards of bots and sites, with a title, at most three short points, one product picture (CLI-198) in the page's language and theme, and one button to `/console`. The picture SHALL load only when it comes near the screen.

#### Scenario: The part
- **WHEN** the home page is drawn in Persian or English
- **THEN** the part is the last one in the products section, has at most three points and one button, and the button opens `/console`
- **AND** nothing else in the page's body opens `/console`

#### Scenario: Theme and language
- **WHEN** the visitor changes the theme or the language
- **THEN** the picture changes to the one of that theme and language, and the page does not move

### Requirement: CLI-202 The console in the showcase
The showcase SHALL have, after the customers' sites, games, bots and integrations, the part "From Dalan" («از خود دالان») with Dalan Console: a phone and a desktop picture (CLI-198), its name, one line and, under the picture, one button «اطلاعات بیشتر» / "More information" to `/guide/console`. The part SHALL have no demo. It SHALL NOT look like a customer's card: the button stays on the site. Under the page's title a button SHALL jump to the part.

#### Scenario: Its place
- **WHEN** a visitor opens the showcase in Persian or English
- **THEN** the part is the last one, under its own title, and its button opens `/guide/console` in the same tab

#### Scenario: Only the picture and the button
- **WHEN** the part is drawn at 320px, 390px or on a desktop, in both languages and themes
- **THEN** the button is its only control and stands right under the picture, with no empty room between them or after it

#### Scenario: Not lost under the customers' work
- **WHEN** the visitor presses the button under the page's title
- **THEN** the page scrolls to the part

#### Scenario: Still while it loads
- **WHEN** the list of the customers' work arrives late
- **THEN** nothing on the screen jumps: the list keeps its place from the start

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

### Requirement: CLI-206 Links to a console carry the language
A link or button of Dalan that opens a site in login mode `passkey`, or one of its passkey pages, SHALL carry the language the user sees on Dalan as `lang=fa` or `lang=en` (SITE-75), before any `#`. A link to any other site SHALL stay as it is. After Dalan's login for a site, the way back to `/.dalan/callback` SHALL have the language only when the user chose one on Dalan.

#### Scenario: Open the console
- **GIVEN** a user who reads Dalan in Persian and has the console `https://mypc.dalans.ir`
- **WHEN** they press "Open console" in My consoles, the console guide or a chat's header
- **THEN** `https://mypc.dalans.ir/.dalan/passkey/open?lang=fa` opens in a new tab

#### Scenario: Add a device
- **WHEN** the same user presses "Add a device"
- **THEN** `https://mypc.dalans.ir/.dalan/passkey/device?lang=fa` opens

#### Scenario: A one-time link
- **WHEN** a bot's check leads to `https://mypc.dalans.ir/.dalan/passkey/bot#<token>`
- **THEN** the browser goes to `https://mypc.dalans.ir/.dalan/passkey/bot?lang=fa#<token>`

#### Scenario: Another app
- **WHEN** the way back of a login is not `/.dalan/callback`
- **THEN** its address is not changed

#### Scenario: The cookie list
- **WHEN** `/privacy-preferences` is opened
- **THEN** it lists the cookie `__Secure-dalan_lang` and what it keeps

### Requirement: CLI-207 A control for each kind of setting
An admin setting SHALL have the control of its kind (ADM-19): on/off one switch; an amount a number field with its unit in the page language, for Persian and Latin digits, its range shown only while the entry differs or is wrong; `list` chips to remove and a field to add; `choice` radio cards; `flags` check boxes; an address, an email and a code left to right. A list SHALL be saved in its stored form. No raw `True` or `False` SHALL show, and no help SHALL ask for a raw value.

#### Scenario: A number in Persian
- **GIVEN** the page is Persian and "Access log kept for" is 180 days
- **WHEN** the row shows and the admin types ۲۰۰
- **THEN** the field had ۱۸۰ with «روز» beside it, the range is now under it, and `200` is saved

#### Scenario: Chips
- **GIVEN** the words `DELETE,حذف`
- **WHEN** the admin adds "remove", removes "DELETE" and saves
- **THEN** `حذف,remove` is sent

#### Scenario: Help in plain words
- **WHEN** the tests read the help of every setting in both languages
- **THEN** none says to separate with a comma, names a stored value that its control shows in words, or holds an internal code such as `access_denied`

### Requirement: CLI-208 Save, default and risky settings
A switch and a radio card SHALL save at once with a toast and go back if the save fails. For the other kinds Save and Cancel SHALL show only while the entry differs from the saved value; Enter SHALL save; Save SHALL be off for a wrong entry. A changed setting SHALL show its default in words and a small "Back to default" button. Before a risky setting is saved or put back, a question SHALL show its name with the old and the new value in words; "Cancel" SHALL leave the saved value.

#### Scenario: A switch that fails
- **WHEN** the admin turns a switch on and the server answers an error
- **THEN** an error toast shows and the switch is off again

#### Scenario: A risky switch
- **WHEN** the admin turns "Own domains for sites" off
- **THEN** a question says from On to Off, nothing is sent before the answer, and Cancel leaves it on

#### Scenario: Not changed
- **WHEN** a setting has its default value
- **THEN** its row has no default line, no "Back to default", no Save and no Cancel

### Requirement: CLI-209 The admin Showcase page
The admin menu SHALL have Showcase («نمونه‌کارها») at `/dashboard/admin/showcase`, only for an admin. It SHALL show the groups of the public page, Sites, Games and Bots, in the public order. A row SHALL have the picture or icon, the name, the address or @username, a badge on a suspended bot, and its actions: up, down, Edit (a site or a game) and Remove. An empty group SHALL say so in one line.

#### Scenario: Not an admin
- **WHEN** a user who is not an admin opens the address
- **THEN** the page says "Not found"

#### Scenario: A phone
- **WHEN** the page is open at 320px in Persian or English
- **THEN** nothing scrolls sideways and each row keeps its actions

### Requirement: CLI-210 Moving and removing on the Showcase page
Up SHALL be off on the first row and down on the last. Each action SHALL be saved at once, draw the list of the answer and end in a toast. After a move the focus SHALL stay on the moved row. Remove SHALL ask first. When the entry is gone, the page SHALL say so and draw the fresh list.

#### Scenario: Move with the keyboard
- **GIVEN** two sites
- **WHEN** the admin presses Down on the first one with the keyboard
- **THEN** it is second, a toast says it is saved, and the focus is on that row

#### Scenario: Removed by another admin
- **WHEN** the admin moves an entry that is gone
- **THEN** an error toast says so and the fresh list is drawn

### Requirement: CLI-211 The form of a showcase site or game
"New site or game" SHALL open a form on the same page: kind, address, the pictures (CLI-214), and in Persian and in English the name, the short line and the picture's text; Edit SHALL open it with the entry's values. The browser SHALL draw a chosen picture on a canvas of the public card's size (1088 by 600), show it before it is saved and send that new picture, so no metadata goes with it. A refusal SHALL be told in the page language and the form SHALL keep its values.

#### Scenario: A new site
- **WHEN** the admin fills the form with a photo of any size and saves
- **THEN** the picture that is sent is 1088 by 600, the form closes, the site is last in Sites and a toast says it was added

#### Scenario: A refused address
- **WHEN** the server refuses the address
- **THEN** an error toast says that the address must start with https and the form keeps every value

### Requirement: CLI-212 Adding the admin's own bot on the Showcase page
"Add my bot" SHALL open a form with only the admin's own public bots that are not listed (ADM-40), a description and a category. With no such bot it SHALL say so and that another builder's bot comes through its request.

#### Scenario: No own bot left
- **GIVEN** every own public bot is listed
- **WHEN** the admin opens "Add my bot"
- **THEN** one line says there is none, and there is no form to send

### Requirement: CLI-213 The showcase picture of the page's language
The public showcase SHALL show the picture and the picture text of the page's language for each site, game and bot (ADM-41, REL-73). Switching the language SHALL switch the picture and SHALL NOT move the page's layout: a site's or game's picture always has the size 1088 by 600. A bot's picture SHALL take the place and the round shape of its icon; a bot without one SHALL show its icon, or its first letter, as in the chats.

#### Scenario: Switch the language
- **GIVEN** a site with a Persian and an English picture
- **WHEN** the visitor changes the page from Persian to English
- **THEN** the card shows the English picture with the English text, and its picture has the same size

#### Scenario: A bot with no showcase picture
- **WHEN** the list has a bot with an icon and no showcase picture
- **THEN** the bot's own icon shows

### Requirement: CLI-214 One picture or one for each language
The form of a site or game, and of a bot's picture ("Picture" on its row), SHALL ask "One picture for both languages" / «یک عکس برای هر دو زبان» or "A picture for each language" / «برای هر زبان یک عکس», then show one or two pictures, each with a preview, choose or replace, and remove. Going from two to one SHALL ask which stays. Nothing SHALL change on the server before Save.

#### Scenario: From one to two
- **GIVEN** a site with one picture
- **WHEN** the admin picks "A picture for each language", adds an English one and saves
- **THEN** the present picture is kept for Persian and only the English one is sent

#### Scenario: From two to one
- **GIVEN** an entry with two pictures
- **WHEN** the admin picks "One picture for both languages" and answers "English"
- **THEN** only the English picture is in the form, and Save keeps it for both languages

#### Scenario: A bot's picture
- **WHEN** the admin opens "Picture" on a bot's row and picks a photo
- **THEN** a square of 512 by 512 is sent with its text in both languages, and with no picture the form says that the bot's icon shows

#### Scenario: Cancel
- **WHEN** the admin cancels that question
- **THEN** the choice is still "A picture for each language" with both pictures

### Requirement: CLI-215 Dictate in a bot chat
The composer SHALL have a distinct, labelled dictation icon in both languages when enabled. Dictation SHALL show and refine words during speech, preserve typed edits, committed sentences, replies and drafts, scroll to the latest words and continue across pauses. Stop SHALL release capture and finalize the remaining words. Sending, leaving or hiding SHALL release capture and discard late results. Dictation SHALL never send a message.

#### Scenario: An editable draft
- **WHEN** a person dictates, types, pauses, continues and stops
- **THEN** the draft shows words before Stop, replaces partial words without repeats and keeps the edits

#### Scenario: End capture
- **WHEN** a person sends, leaves or hides the chat
- **THEN** the microphone stops and late results cannot change the box

#### Scenario: Voice remains separate
- **WHEN** a bot chat opens with an empty box, in Persian or English
- **THEN** the only microphone is the dictation button, there is no record button or record bar, Send is shown and pressing it sends nothing

#### Scenario: Dictation off
- **WHEN** a bot chat opens while dictation is off
- **THEN** the message bar has no microphone control and Send stays in its place

### Requirement: CLI-216 Verified speech files
The site SHALL serve pinned speech files locally. The browser SHALL fetch them on first use with progress, keep them in IndexedDB where available and verify sizes and SHA-256 before use. Only the speech worker response SHALL permit WebAssembly compilation. The admin SHALL control availability and limits.

#### Scenario: Prepare again
- **WHEN** a new worker loads a previously checked pack with one damaged file
- **THEN** only that file needs another download

#### Scenario: Policy
- **WHEN** the page and worker scripts are served
- **THEN** only the speech worker has wasm-unsafe-eval

### Requirement: CLI-217 Local streaming in Persian and English
The client SHALL capture small mono chunks in an AudioWorklet and stream them to a reusable TinyASR worker in one selected language per session. It SHALL keep audio local, bound stalled work, and use no alternative recogniser.

#### Scenario: Both languages
- **WHEN** real Persian and English speech is streamed in the matching sessions
- **THEN** each yields live words and a final transcript, and repeated audio runs faster than real time

#### Scenario: Stalled preparation
- **WHEN** preparation stalls beyond the configured interval
- **THEN** the user can retry and the microphone is free

### Requirement: CLI-221 Dictate a draft offline

A visited chat SHALL reopen offline for drafting. The installed app SHALL reopen the latest visited chat offline. Dictation SHALL show live words from saved scripts and verified speech files without requesting them from the server. Missing or damaged files SHALL be explained. Text SHALL stay in the CLI-88 draft until the user sends it. Logout or known session expiry SHALL clear offline chat access.

#### Scenario: Dictate again offline
- **GIVEN** dictation has worked in a bot chat and the browser has kept the files
- **WHEN** the person reloads that chat offline and starts dictation
- **THEN** words appear before Stop, and the draft can be opened from the installed app and survives reconnecting without a send

#### Scenario: Files unavailable offline
- **GIVEN** a visited chat without a complete verified speech pack
- **WHEN** the person tries dictation offline
- **THEN** the composer shows a short message to connect for the files and keeps the existing draft

### Requirement: CLI-218 Transcribe an audio caption
When speech is enabled, the client SHALL offer transcription on picked, pasted and dropped audio. Only a press SHALL start it. The editable caption SHALL show words during recognition, keep the user's typing and leave the original audio available for explicit Send.

#### Scenario: An audio attachment
- **WHEN** a person attaches audio by each route, requests transcription, edits the caption during recognition and sends
- **THEN** the caption shows partial words before completion, retains edits and accompanies the unchanged file only after Send

#### Scenario: A recording
- **WHEN** a person attaches an audio file recorded earlier and chooses transcription
- **THEN** the file waits with its editable transcript until the person sends it or cancels

### Requirement: CLI-219 Read a voice or audio message
Each voice and audio player in a bot chat SHALL offer local transcription when speech is enabled. Only a press SHALL start it. The client SHALL display progressive text under the corresponding player without writing to the composer or sending anything.

#### Scenario: Read a message
- **WHEN** the person requests words on a voice or audio message
- **THEN** the player shows words before completion, keeps them across chat redraws and leaves the draft unchanged

### Requirement: CLI-220 Bounded local audio processing
The client SHALL use the browser to decode OGG, OPUS, MP3, WAV, M4A and WEBM where supported. It SHALL feed 16 kHz mono chunks with back-pressure to the same TinyASR instance as dictation. It SHALL disable competing starts while busy, respect admin size and duration limits, keep audio local and use no other engine. Cancel SHALL stop work, release file resources and ignore late results at any stage.

#### Scenario: Browser formats
- **WHEN** each format is selected
- **THEN** a supported file yields words and a file the browser cannot decode gives one short local error

#### Scenario: Long audio and cancellation
- **WHEN** a long file is processed or the person cancels during preparation or recognition
- **THEN** the page remains responsive, recognition waits for each chunk and cancellation permits another session without late edits

#### Scenario: One recogniser
- **WHEN** a person alternates dictation and file recognition
- **THEN** the actions exclude each other and reuse one loaded model

#### Scenario: Admin bounds
- **WHEN** the file exceeds the configured byte or time limit
- **THEN** transcription is refused and the original attachment remains available

### Requirement: CLI-222 One loaded speech engine
The client SHALL keep one loaded speech engine per page for dictation and file transcription. A chat change or a hidden page SHALL stop the microphone and the running work, and SHALL NOT unload the engine. No audio, text or session SHALL pass to another chat. Logout or an ended session SHALL end the engine. After the admin's idle time without use (default 10 minutes) the client SHALL free it.

#### Scenario: Other chat and hidden tab
- **GIVEN** dictation has run in one chat
- **WHEN** the person opens another chat, hides the tab, shows it again and dictates
- **THEN** the engine was loaded once, the microphone stopped at each leave and no earlier words appear

#### Scenario: Idle
- **WHEN** no speech is used for the idle time
- **THEN** the engine is freed and the next dictation loads it again

#### Scenario: Logout
- **WHEN** the person logs out
- **THEN** the engine ends

### Requirement: CLI-223 Send is a paper plane
In a bot chat's message bar, Send SHALL be a square primary button that shows only a paper plane icon pointing to the end side (mirrored in Persian). Its accessible name and title SHALL be "ارسال" in Persian and "Send" in English. The big editor's Send is not changed.

#### Scenario: Icon with a name
- **WHEN** a bot chat opens in Persian or English
- **THEN** the send button has no visible text, shows the paper plane and is found by its name

### Requirement: CLI-224 Delete a message in the chat
A message's menu (CLI-52) SHALL end with Delete, red with a bin icon, for a message of either side, by mouse, finger or keyboard (Enter opens the menu, the arrows walk it). It SHALL ask first (CLI-143): for the user and the bot, no undo, and the bot's program may have its own copy; then call REL-74. The message SHALL leave the screen when the server answers, or answers `message_not_found`, with a toast. Any other failure SHALL keep it and show an error toast.

#### Scenario: Delete
- **GIVEN** a bot answer in the chat
- **WHEN** the user opens its menu, picks Delete and confirms
- **THEN** the client calls `DELETE /api/bots/{bot id}/messages/{id}`, the message is gone and "Message deleted." shows

#### Scenario: Cancel
- **WHEN** the user picks Delete and then Cancel, or presses Esc
- **THEN** nothing is sent and the message stays

#### Scenario: Keyboard only
- **GIVEN** the focus is on a message
- **WHEN** the user presses Enter, End, Enter, and then Cancel
- **THEN** nothing is sent and the focus is on the same message

#### Scenario: Offline
- **GIVEN** the device has no network
- **WHEN** the user confirms Delete
- **THEN** the message stays and an error toast shows

#### Scenario: Near the edge
- **WHEN** the menu opens at the bottom end corner of a 320px wide screen
- **THEN** all three rows are inside the screen

### Requirement: CLI-225 Clear the messages of a bot chat
The bot's details (CLI-115) SHALL end with a "Clear all chat messages" button, apart from the link and Share. It SHALL ask first like CLI-224, naming the bot and saying that the chat and the link with the bot stay, then call REL-75 with the newest `id` held when the question opened. Then the details SHALL close with a toast. The message box, the command menu, the reply keyboard and the draft SHALL stay, with no Start button while the chat is active.

#### Scenario: Clear
- **GIVEN** the chat of `@mofidbot` with messages up to 41
- **WHEN** the user opens the details, presses "Clear all chat messages" and confirms
- **THEN** the client calls `DELETE /api/bots/{bot id}/messages?up_to=41`, no message is shown, and "Messages cleared." shows

#### Scenario: The user can go on
- **GIVEN** the box has the unsent text "half" and the chat was cleared
- **WHEN** the page is loaded again
- **THEN** the message box shows with "half", and there is no Start button

#### Scenario: A message comes while the question is open
- **GIVEN** the question opened at message 41
- **WHEN** message 42 arrives and the user confirms
- **THEN** the call has `up_to=41` and message 42 is still shown

#### Scenario: Cancel
- **WHEN** the user presses Cancel
- **THEN** nothing is sent and the details are still open

#### Scenario: Failure
- **WHEN** the call fails
- **THEN** the messages and the details stay and an error toast shows

#### Scenario: Nothing to clear
- **WHEN** the details open in a chat that shows no message
- **THEN** "Clear all chat messages" is off

### Requirement: CLI-226 A deleted message never comes back
Once a copy of a message with `deleted` arrived, no other copy of it SHALL show, from the live stream, a sync, an older page or a send, whatever its order. Every message with an `id` below `oldest` (REL-16), or up to the `id` of a message with `cleared` (LIVE-02), SHALL leave the list and the pinned bar and never come back. This SHALL hold for every open tab and device of the user, and for one that was offline at its next sync.

#### Scenario: Old page after a delete
- **GIVEN** the list starts at message 50 and a page with messages 1 to 49 is on its way
- **WHEN** the deletion of message 3 arrives before that page, which still has message 3 with its text
- **THEN** message 3 is not shown

#### Scenario: Another device
- **GIVEN** the chat is open on a phone and a laptop
- **WHEN** the user clears it on the phone
- **THEN** the laptop shows no message and no pinned bar, without a reload

#### Scenario: Offline device
- **GIVEN** a laptop slept with messages 1 to 50 on the screen, and the chat was cleared up to 50 and got message 51
- **WHEN** the laptop connects again
- **THEN** it shows only message 51

#### Scenario: The stub was swept too
- **GIVEN** a tab holds messages 1 to 50, and the server has only 60 and up, with `oldest` 60
- **WHEN** the tab syncs
- **THEN** no message below 60 is shown

#### Scenario: Older page of a cleared chat
- **GIVEN** a page of older messages is on its way
- **WHEN** an event with `cleared` true and id 50 arrives first
- **THEN** no message of that page up to 50 is shown

### Requirement: CLI-227 Button icons on the bot's page
A bot's page (CLI-49) SHALL have a card "Button icons" with the count and limit, "New icon", and a row for each icon: its picture on a light and on a dark button, whatever the page's theme, its name and look, then Copy, Edit and Delete. Copy SHALL give the button JSON with that name. Delete SHALL ask first (CLI-143). At the limit New SHALL be off, with a note. With no icon it SHALL show the small empty state. Each action SHALL end in a toast.

#### Scenario: Rows
- **GIVEN** a bot with `github` (tint) and `logo` (own colours)
- **WHEN** its owner opens the page in the dark theme
- **THEN** each row shows the icon on a light and on a dark button, and the count says 2 of 50

#### Scenario: Copy
- **WHEN** the owner presses Copy at `github`
- **THEN** `{"text": "github", "icon": "github"}` is copied and a toast says so

#### Scenario: Limit reached
- **GIVEN** a bot with 50 icons
- **WHEN** the page opens
- **THEN** New is off and a note says the limit; after a delete New is on

#### Scenario: Fits the screen
- **WHEN** the card with a 32 character name is shown at 320, 740 by 360 and 1280 pixels, in both languages and themes
- **THEN** nothing scrolls sideways, and rows and buttons pass the alignment test (CLI-184)

### Requirement: CLI-228 Add and edit an icon
"New icon" and Edit SHALL open one form: an SVG or PNG file, a name and the look ("Follows the text colour", chosen first, or "Own colours"). The name SHALL be filled from the file's name, made valid. In Edit the file SHALL be optional, and a changed name SHALL first say that buttons with the old name will show their text. A file over `max_kb` SHALL be refused before it is sent. A refusal SHALL show its reason in the page's language and keep what was typed.

#### Scenario: Name from the file
- **WHEN** the owner picks `GitHub Logo (1).svg`
- **THEN** the name field says `github-logo-1`

#### Scenario: Unsafe file
- **WHEN** the server answers `unsafe_icon`
- **THEN** the form stays open with the name kept, and says what is not allowed and to turn text into shapes

#### Scenario: Rename
- **WHEN** the owner changes the name in Edit and saves
- **THEN** the question comes first; Cancel changes nothing

#### Scenario: Look only
- **WHEN** the owner picks "Own colours" in Edit with no file and saves
- **THEN** only the look is sent, and both pictures of the row change

#### Scenario: Preview like the saved picture
- **WHEN** the owner picks an SVG of plain shapes that has a `class` and `stroke="currentColor"`
- **THEN** both samples show it before the save: in their text colour for "Follows the text colour", in black for "Own colours"

### Requirement: CLI-229 Icons on chat buttons
An inline or reply button with a known icon SHALL show it before its text, at the start of the button's direction and never mirrored. A tint icon SHALL have the colour of the button's text in both themes and every `style` (CLI-13); another keeps its own. Height, equal widths, the ↗ mark and the press in progress (CLI-53) SHALL stay as without an icon. Until the picture is loaded, and when the name is unknown or the load fails, the button SHALL show its text, never an empty button.

#### Scenario: Colours
- **GIVEN** tint icons on a plain, `success`, `danger` and `primary` button
- **WHEN** the chat is shown in light, in dark and with forced colours
- **THEN** each icon has its button's text colour, and a change of theme changes it with no new load

#### Scenario: Direction
- **WHEN** a button has a Persian text, and another an English one, in either page language
- **THEN** the icon is at the right of the Persian text and at the left of the English one

#### Scenario: Missing or failed
- **WHEN** the name is not in the list, or its picture answers 404
- **THEN** the button shows its text with no empty place, and works

#### Scenario: Same rows
- **GIVEN** a keyboard with rows of 5, 4 and 3 buttons, some with icons, at 320 and 1280 pixels
- **WHEN** the chat is shown
- **THEN** the buttons of a row have one height and one width, nothing scrolls sideways, and icon and text share a centre line

#### Scenario: Room for the text after removal
- **GIVEN** a short message with three inline buttons, two showing only their icons
- **WHEN** both icons are removed and their labels are `Refresh` and `پسندیدن`
- **THEN** each label fits on one line at 320 and 1280 pixels, with no change to the row width

### Requirement: CLI-230 An icon alone keeps its name and its work
With `icon_only` a button SHALL show only the icon while its picture is there, with the button's text as its `aria-label` and `title`. Without the picture it SHALL show the text. An icon beside a text SHALL be hidden from screen readers. A press SHALL do the same as with the text: a reply button SHALL send exactly its `text`, an inline one its `callback_data`, `url` or `switch_query`.

#### Scenario: Reply button
- **GIVEN** a reply button with text "Pull Requests" and only the icon shown
- **WHEN** the user presses it by mouse, finger or keyboard
- **THEN** "Pull Requests" is sent, and shows in the chat as the user's message

#### Scenario: Screen reader
- **WHEN** a screen reader reads a button with only an icon, and one with icon and text
- **THEN** each has exactly the button's text as its name, once

#### Scenario: Waiting for the bot
- **WHEN** the user presses an inline button with only an icon
- **THEN** it shows the skeleton of CLI-53 with the same size, and its name stays the text

### Requirement: CLI-231 Saved icons
The client SHALL read a bot's icon list when its chat opens and when the status names another version. It SHALL load only the pictures that loaded messages use, at most 4 at a time. The service worker SHALL answer `/button-icons/` from its own cache first, also offline, and save only a 200. A new list SHALL drop that bot's saved pictures that are not in it; a logout or an ended session SHALL drop all. `/api/` SHALL stay never cached.

#### Scenario: Once
- **GIVEN** a chat with 30 buttons with the same icon
- **WHEN** the chat is opened, left and opened again
- **THEN** the picture was asked for once from the server

#### Scenario: Offline
- **GIVEN** a chat with icons shown, then no network
- **WHEN** the user goes to another open chat and back
- **THEN** the icons show; one that was never loaded shows its text

#### Scenario: Replaced while the chat is open
- **WHEN** the owner replaces `github` and the next status answer comes
- **THEN** old and new messages show the new picture, and the old address is not in the cache

#### Scenario: Removed while the chat is open
- **WHEN** the owner removes `github` and the next status answer comes
- **THEN** its buttons show their text and still work

#### Scenario: Logout
- **WHEN** the user logs out
- **THEN** the cache of button icons is gone, and the app still opens offline

#### Scenario: Too many calls
- **GIVEN** a picture answers 429 with `Retry-After`
- **WHEN** the client loads it
- **THEN** the text shows, it asks once more after that time, and never in a loop
