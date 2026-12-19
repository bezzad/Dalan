# UI design system

This is the canonical design system for Dalan. Use ngrok's public site and dashboard as references for visual hierarchy, grouped navigation, compact forms and data tables. Keep Dalan's identity, Persian and English copy, and product flows.

## Foundations

- `ui/tokens.css` defines semantic colors, type, spacing, control sizes, corner radii and shadows. `ui/controls.css` supplies shared controls. The client copies both files into its build, the agent embeds both in its Native AOT executable, and standalone site pages include the needed CSS in their HTML.
- Use `--bg` for the canvas, `--surface` for panels and `--surface-2` for inset surfaces. Use `--line` for decoration and `--control-line` where a boundary identifies a control. Use `--brand` for the main action or focus, `--brand-soft` for selection, and `--danger` for error or destructive actions. Keep signal colors paired with a label or icon.
- An explicit theme sets `color-scheme`. With no override, colors follow the device. Changing a semantic color means editing its one `light-dark()` declaration and checking both themes. Browser theme-color metadata uses the same canvas colors.
- Base spacing is 8, 16, 32 and 64px. Standard controls are 40px, compact actions 32px, header icon buttons 36px and composer rows 44px. Keep feature-specific measurements in the surface stylesheet where their use is visible.
- Navigation changes at 760px. Use flexible columns that can shrink and let content wrap. Use logical properties for layout and isolate machine addresses, keys and code in their natural direction. Check 320px portrait and 740×360 landscape with zoom available.
- Nothing from another host: fonts and icons are in the page (rule 7).
- Font: Inter for Latin letters, Vazirmatn for Persian (both OFL, copied from npm by `client/build.mjs`).
- Display font (CLI-103), only for the big titles of the home page (`--display`): Source Serif 4 for Latin letters, Noto Naskh Arabic for Persian (both OFL, from npm). Monospace is the system's own (`--mono`).
- Small text on public pages (CLI-76): section labels (`.label`) use `--text-label`, 14px (15px in Persian); diagram and tag text (`.frame-label`, `ul.guards`, `.branch .box`, `.tag`, `.soon`) uses `--text-small`, 13px (14px in Persian). Nothing on a public page is smaller; code blocks keep their own size.
- Logo: the Dalan gate (`client/src/logo.ts`), an outer arch around a door. The favicon is the round version (`public/icons/icon.svg`); the app icons are square. Wherever the gate stands for Dalan (site header `.mark`, login `.login-logo`) it is white on the dark green `--logo-tile` (#0b7a61) in both themes, like the icons, never bare. The not-found page (CLI-40) uses the owner-approved local WebP (not an icon). `ui/not-found.css` is shared by the client and standalone site pages. Its dark green artwork colours and gradient primary button are a scoped exception to theme colours; keep the existing header, native controls, localized text and reduced-motion support.

## Reuse and review

- Follow this guide for every product UI change. The root `CLAUDE.md` imports it for Claude Code and `AGENTS.md` directs other agents here. Record reused primitives, verification and any necessary exception in the PR.
- The existing client CI checks the instruction wiring and canonical token sources in `style.test.ts`, and the links and button variants in `links.test.ts`. Review new component choices, layout and untested states against this guide and the affected screenshots.

- Use the production factories for buttons and links (`buttons.ts`), labeled fields (`field.ts`), data tables (`table.ts`), confirmations (`ask.ts`), notifications (`toast.ts`), settings and badges (`settings/row.ts`), and guide status (`readyView` in `flow.ts`). Use the console's local helpers in `Console/web/ui.js` with the shared CSS. Console terminal fonts, embedded gate markup, message content and artwork have their own presentation requirements. The console keeps its existing compact radius overrides (`--field-radius` and `--radius-s/m/l`).
- Open `/design-system` on a Development host to check production components, states, themes and directions. The gallery uses synthetic examples, an independent entry point and a server-issued HTML marker.
- Add an example or a fixture for new reusable variants. Verify focus, labels, contrast and wrapping in both languages and themes. Review the affected area’s before and after images from the advisory `ui-test` workflow. For a dashboard-only edit in shared CSS, dispatch it with `area=dashboard`. Record intentional changes and findings in the PR and keep applicable OpenSpec requirements current.

## Page frame
- **Header on every page**: logo and "دالان" on one line, a link to `/`, at the start. At the end the same tools (`headerTools`): the round language button (only a globe; one click switches Persian and English, Persian first), the round theme button of the same size (36px), the bell for a signed-in user, then "Log in" or the user menu. No page drops it; language never sits among the menu links.
- **Bell (CLI-96)**: a round 36px button with Dalan's `bell` glyph and a small red count at its top end corner (none at 0, "99+" over 99). It opens a panel like the user menu (340px; on a phone a full-width panel under the header): the title, only the unread notices (title, grey text, grey time), "More" for the next page, or "No new notices", and "All notices" (the inbox page). Opening it marks the shown ones read, so a read notice never shows there again. A notice with a link opens it in the app (a path of this site only). The count is read again on each screen change and when the inbox page changes it (the live stream has no inbox event yet). The chat header has it too, before the user menu.
- **Console icon (CLI-153)**: a round 36px button with the Console app's own icon (dark tile, orange prompt, green dot) after the bell and before the user menu in the chat header, shown only to the builder of the bot: its linked site (the server gives `console_url`), else the builder's console site (a passkey site). It opens the console site in a new tab; only an http(s) link is used.
- **Inbox page (CLI-127)**: `/dashboard/inbox`, one card of rows (`.rows`): title (bold while unread, grey once read), grey text and time, then "Open" (when the notice has a page), "Mark read" or "Mark unread" and "Delete" as small buttons. "Mark all read" and "Clear all" (asks first) on top of the card (`.list-actions`); "More" under it; the small `.empty` when there is none.
- **Connection ring** (CLI-75): no bar and no toast when the live stream is down. A thin `--brand` ring turns around the bot's icon in the chat header, or around the Dalan mark on other screens; with reduced motion it is still and dashed. Hover shows "Connected" or "Connecting…". A hidden `role="status"` text tells screen readers. The page never moves.
- **Header links** (public pages, CLI-42): only Plans, Showcase and Guide. FAQ and Privacy live in the footer only, and so do About us and Contact us (CLI-56).
- **Phone (below 760px)**: the links fold into a round ☰ button after the tools; it opens a panel with one 48px row per link, closed by a link, a click outside or Escape. "Log in or sign up" becomes "Log in"; a long user name is cut with "…". Under 360px the logo stands without the name. Every page fits 320px and 360 by 740 portrait and 740 by 360 landscape, with no sideways scroll.
- **Public pages**: the full site header, and the footer with the big half-cut wordmark. On a short page the footer sits at the bottom of the screen (CLI-73: `margin-block-start: auto`, never fixed); on a long page it follows the content. Under the footer columns, one small grey line `© 2026 Dalan v1.1.0` (CLI-72): this year, and the version from `/api/public/settings` (`/health` is private).
- **Landing page** (CLI-26): only what Dalan does, its features and its plans. The hero has a few words, like ngrok's (a two-line title and one short line saying it is free), and one call ("Get started (free)" for everyone, logged in or not, to `#plans`; CLI-136), a light pill, monospace capitals in English) on a soft still cloud; under it a strip of names (languages and frameworks) that moves slowly to the end side with faded edges, still and wrapped with reduced motion (CLI-105). Each plan card has "Get started" to its guide; `/guide` first asks which plan.
- **Try it now** (`#try`, CLI-26): the only command on the landing page: the site agent's install line: the system picker and the command pill (CLI-135), the live demo (CLI-106): a light browser with a small site at `mysite.<sites domain>` and a dark terminal over its end corner that types the commands, then logs each page opened in that browser (newest on top); all at once with reduced motion; on a phone the terminal sits under the browser. Then two plain buttons with an arrow to the site and bot guides.
- **A colour per card** (CLI-104): `.tone-green`, `.tone-blue`, `.tone-violet`, `.tone-amber` set `--tone`; the badge, the label, the ticks and the traffic picture use it. On hover a plan card takes a soft tint of it and its button turns light; the whole card is its "Get started" link, with a hand cursor (CLI-109). The "What you get" and "Why Dalan" cards use the standard card header.
- **Traffic pictures** (CLI-107): dashed lines in the card's colour whose dashes march the way a request goes (down into Dalan, out from the middle of the fork, down to the computer), each with a small arrow at its end. Still with reduced motion.
- **Header links** in English are small monospace capitals (CLI-103).
- **Screen edges (CLI-128)**: every screen keeps out of the status bar, notch and home bar with `--safe-top`, `--safe-bottom`, `--safe-left`, `--safe-right` (the `env(safe-area-inset-*)` values). Top: 12px under the inset; bottom: the larger of 12px and the home bar. In the app installed on an iPhone the top gets 16px more, clear of the blur iOS draws under the status bar (a page cannot turn it off). The bars take the page colour of the theme (`theme-color`).
- **Width**: public pages up to `--page-width`. Inner pages (`main.wide`) up to 960px; a simple list or chat may stay narrow. Below that, a 16px side gutter. No sideways scroll on a phone.
- **Page title row**: Back, the title, then the main action of the page as one primary button at the end (for example "New bot"), and Documentation after it on a list page (CLI-110).

## Cards, forms and lists
- A section is a `card`: 1px line, round corners, `--surface`. One topic per card. On a desktop, settings cards may sit in two columns (`main.cols`).
- In a standard card with a header icon, use `.card-head` for one row. Put the icon at the inline start and the title beside it, centered on the icon. Keep this layout in RTL, LTR and on narrow screens. Animated home page plan cards use their own illustration layout.
- A form opens when needed (for example the create form under "Create bot"), not always. Labels above fields; short help under the field in `note`. Two short fields sit side by side on a desktop.
- A list with ticks is `ul.ticks`: the icon sits in the middle of the first text line (`margin-block-start: calc((1lh - size) / 2)`), so it lines up in both fonts, on one line or many.
- A list of things is one card of rows (`.rows`): name and small grey detail at the start, status, then small actions (`button.small`) at the end.
- Tokens, keys and commands: monospace code block, dark in both themes, with Copy.

## Alignment (CLI-184, CON-127)
Everything lines up; nobody has to ask for it (owner, 2026-12-09). `tests/client-e2e/alignment.spec.ts` measures it in both languages, on a phone and a desktop, and fails CI over 1 px.
- **Shared edges**: the rows of one list (cards, `.rows` items, menu rows) share both edges. The list's title starts on that edge.
- **One line**: the controls of one group (a header, a list head, a row's actions, a popover head) sit on one centre line (`align-items: center`), never on the text baseline.
- **One size**: the icon buttons of one group have one size (36px header and list head, 40px card actions, 32px in a popover head); a count badge sits on the corner and never changes the size.
- **Gaps**: only spacing tokens (`--space-s`, `--space-m`, `--field-gap`, `--console-space-*`), and one gap inside a group.
- **Row actions**: at the row's end, the same distance from it on every row; the main action outermost (Archive), the others before it (Threads).
- **RTL**: logical properties only (`inline-start/end`, `margin-inline`), so RTL is the exact mirror of LTR.
- A new list, header or row of buttons gets a line in the alignment test.

## Buttons and links (CLI-170, CLI-171)
**There is no bare text link on the site, the guides, the console or the gate pages** (owner, 2026-12-02 and 2026-12-03). No underline, no green text that acts as a link, no "see all →". Everything a person presses is one of the variants below, so the site looks the same everywhere. A test (`client/tests/links.test.ts`) fails CI when a new `<a>` is not one of them.

| Variant | Class | Made by | Used for |
|---|---|---|---|
| Primary | `button.primary`, `a.button.primary` | `linkButton(…, { variant: "primary" })` | The one main action of a card or row: Start, New …, Open console, the next step's guide |
| Plain | `button`, `a.button` | `linkButton(href, label, { go })` | Every other action, and every link to another page: Documentation, My apps, Open the chat, All notices, Privacy |
| Small | `.small` (32px) | `linkButton(…, { small: true })`, `smallButton()` | Actions beside a row's text: Open, Mark read, Delete, End, Change, Copy, Send again |
| Danger | `.danger` | `smallButton(…, "danger")` | Removes something; it asks first (`ask()`) |
| Back | `button.back` | `backButton(label, onclick)` | Back to the page before: an arrow to the start side (mirrored in Persian) and the word. Never "‹ Back" as text |
| Icon | `.round` | `h("button", { class: "round", title, "aria-label" })` | Icon only, round 36px (32px in a pill): language, theme, bell, settings gear, Copy in a pill. Always a `title` and `aria-label` |
| Other site | `a.button.out` | `linkButton(url, url, { external: true })` | Opens another site in a new tab (`noopener noreferrer`): an app's address, a domain. The address left to right, then the ↗ glyph |
| With AI | `button.ai` | `h("button", { class: "ai" })` | "With AI" (sparkle), beside New … |

- Sizes: 40px normal, 32px `small` (always inside a note or status box, CLI-174), 36px in the header, 44px on the login card and the home page's big calls. The words sit in the middle on both axes (`inline-flex`). Buttons in one row line up with the text beside them; never push one button down with a margin.
- Inside a wide page a button is as wide as its words, never full width. Full width only on the login card.
- One primary (green) button per card or row. All others are plain.
- An in-app link keeps the app's own navigation: `linkButton(path, label, { go })` (no page load).
- A sentence never holds a link. Write the sentence, then the button after it (for example "Put the token in your bot's code." then "Guide").
- Public pages draw `a.button` as a round pill (ngrok's look); app pages use the 10px corner. Same variants on both.
- **Parts that are an `<a>` but not a button** (each has its own style, the text colour, no underline): a header, side menu or footer item (`a.nav`), an item of a drop-down (`a.item`), a whole row of a list or table (`a.line`, `a.row-open`), a whole card (`a.card`), the logo (`a.home`) and the cookie gear (`a.round`). Nothing else.
- Only the text of a bot's own message (`.messages`, CLI-54) and of the console AI's answer keeps the look of a link: it is their content, not our page.
- Plain buttons have a `--control-line` boundary at 3:1 or better against the canvas and panel in both themes. Cards, rows and dividers use `--line` (CLI-71, WCAG 2.2 1.4.11).
- A step that cannot be undone (new token, delete) asks first, in Dalan's own box (`ask()` in `client/src/ask.ts`, CLI-143): the text, then Cancel and the step's own word, red when it removes something. Never the browser's `confirm()` or `alert()`.

## Note and status boxes (CLI-174)
A box that warns, explains or shows a live status (`.waiting`, `.console-have`, `.card.problems`) is one block of its own (owner, 2026-12-03).
- **Room**: at least 5px from everything around it, never touching a step number, a title or another box. In a page it has `--space-l` (32px) above the next part; inside a step the step's 12px gap. `tests/client-e2e/boxes.spec.ts` measures every box on the guides, on a computer and an iPhone; a new kind of box goes into its list.
- **Text, then one action**: the sentence is whole, then its one button after it, never inside the sentence. Made with `readyView(text, action)` (`client/src/flow.ts`): the button at the end side on a computer, under the text on a phone.
- **Small button**: a button in a box is always `small` (32px). Green (`primary`) only for the box's main action (Open console); a link to another site stays `out`.

## List pages (CLI-110)
The dashboard lists things; it never teaches setup. A bot or app in a list is already made, so its page shows only its own values. Setup steps, install lines and code samples live only on the public guides (`/guide/bot`, `/guide/site`, `/guide/login`) and `/llms.txt`. Reference: ngrok's dashboard, its principles only (owner, 2026-11-28).
- **Actions**: a list page (My bots, My apps, Access keys) has two actions: "New …" (`newButton`: the one primary button, a `plus` glyph and the noun: "New bot", "New app", "New key") and "Documentation" (`docsMenu`: a plain button with `book` and `down` glyphs that opens a small menu of the public guides; a link, a click outside or Escape closes it). A workspace page puts them at the end of its title row; a settings section puts them on top of its card (`.list-actions`). A one-item page (a bot's page) has Documentation only.
- **Empty state** (`.empty-state`, `emptyState()`): in place of an empty list, one block in the middle of the page, its content at the start side: a 64px `--brand-soft` square with the page's 32px glyph in `--brand`, the noun as a big title (28px), one paragraph (16px, `--muted`) that says what the thing is and why it helps, then "New …" and Documentation in a row. No other card, list or hint on the page. Room under it for the open menu.
- **New** opens the create form (its own page, or a card on top of the list); after it, the item's own value is shown once (a token, a key, the one command of a new app) with Copy and Close.
- **Words**: titles and buttons have no full stop; the paragraph is one or two plain sentences, never steps.
- **Phone**: the title keeps its line; New and Documentation go under it.
- **Menus inside the screen (CLI-125)**: every drop-down (`details.menu`: Documentation, bell, user menu) opens inside the screen with an 8px margin; `keepMenusInside` moves a panel back in and caps its width. Menu lines are short (two or three words), never a page title.
- The small `.empty` (bell, admin tables) stays for small panels: a centred grey icon and one line.
- **With AI** (CLI-150): My bots and My apps have `button.ai` (sparkle, brand colour) after "New …", also in the empty state. A bot's and an app's page have a "Run it" card: "Step by step" and "With AI" (primary), to the guide with that bot or app chosen. No prompt on a dashboard page.
- **Console** (CLI-162): My apps has `button.console-open` (terminal glyph, plain) after With AI, also in the empty state; it opens `/guide/console`. Its last step shows **Open console** as a primary button, never a text link.

## Addresses

- The dashboard and its sections use `/dashboard/…`, including `/dashboard/keys` for access keys. Keep earlier addresses as redirects for saved links. Chat opens at `/@<username>` with its own frame.
- Keep one canonical address per screen (CLI-51). Reload and Back return to the same screen. A bot's page shows its own values. The token is shown immediately after create or New token.
- Use [docs/PAGES.md](PAGES.md) for the routes and their access rules.

## Chat (like Telegram)
- Message text 14px, line 1.35, time 12px: the `--message-*` tokens (CLI-48).
- The bot's reply keyboard sits under the input, where a phone keyboard would be. Rows exactly as sent; a row's buttons share its width. ⌨ in the input bar hides and shows it (not for a persistent one) (CLI-07).
- Button colours: `success` green, `danger` red, `primary` blue (`--primary`), each with its `--on-*` text colour. Link buttons have a small ↗ (CLI-13).
- The microphone button (Dalan's line `mic` icon, CLI-80) takes Send's place while the input is empty; voices and audio use Dalan's own player (CLI-16, CLI-46).
- 📎, paste and drop open one card above the input; the input is the caption (CLI-47).
- Bot icons are round; the picker opens the icon editor (round frame, drag, zoom) before upload; no icon shows the first letter (CLI-50).
- **Status light** (CLI-128): a 12px dot (16px on the bot's page) at the icon's bottom right, in both directions, with a 2px ring of the background: `--light-on` green, `--light-slow` orange, `--light-off` red. Its title says it in words. In the chat header, the chat list, My bots and the bot's page.
- Reply: a message's menu (right-click, long press), a double-click or a swipe left. The bar above the input shows the quote with ✕; a bubble that replies shows the quote on top, and a click on it goes to the message (CLI-52).
- Typing `/` opens a list above the input with the bot's commands that start with the typed text, each `/command` and its description, left to right. Click, tap or Enter sends; Tab completes; ↑ ↓ move the mark; Esc closes (CLI-74).
- Enter (CLI-85): with a mouse and keyboard Enter sends and Shift+Enter or Ctrl+Enter adds a line; on a phone or tablet (coarse pointer, read at each key) Enter adds a line and only Send sends; never while an IME composes.
- **Header** (CLI-45, owner 2026-11-28): quiet, like Telegram. The bot's 40px icon and its name (bold, one line, `…` when long) are one round-edged button; then search, the bell, the user menu and the Dalan mark. No `@username`, status text or theme button there (only the status light, CLI-128): the theme is a line of the chat's user menu, before Log out.
- **The bot is answering** (CLI-151): under the name in the header, a 13px `--brand` line says what the bot does ("typing", "sending a file", ...) with three blinking dots (still with reduced motion), for the event's seconds or until the bot's message arrives.
- **Ticks** (CLI-152): after the time of a user message, one line tick (`sent`, `--muted`) when it is saved, two (`received`, `--brand`) when the bot got it; none with "not delivered" and none on bot messages.
- **Bot's details** (CLI-115): a press on the icon or name opens a centred `dialog.modal` (360px): ✕ in the corner, an 88px icon, the name, `@username · status` in grey, the QR code (REL-60) 200px on white, the link in mono with Copy in one bordered row, and a full-width Share where the device has a share sheet.
- **Message bar** (CLI-116): one line of text and every button beside it are `--compose-row` (44px) high, so each button sits in the middle of the box; the bar keeps `align-items: flex-end`, so when the box grows the buttons stay at its bottom.
- The box grows with its text to `--compose-max-height` (about six lines, at most 30dvh, like Telegram), then scrolls; its buttons stay their size at the bottom; one row again after a send (CLI-86). Over 3 lines a small expand button (two diagonal arrows) sits in its corner and opens the big editor: the same box moved into a `dialog.modal`, full screen on a phone or under 600px, 80% in the middle otherwise; Send and Close; Esc keeps the text; Ctrl+B and Ctrl+I put `**` and `_` around the selection (CLI-87).
- Each chat keeps its unsent text in this browser (`dalan.draft.<user>.<bot>`); a send removes it, logout removes all (CLI-88).
- A photo, or a JPEG, PNG, GIF or WebP document, shows as a picture; a tap opens a black full-screen viewer with pinch, double tap and pan, Download and Close; Esc closes (CLI-89). SVG stays a download.
- **Console terminal tabs** (CON-71): a bar on top of the Terminal tab, like a Linux terminal: each shell is a rounded tab (name, then a small ×), the shown one in `--brand-soft` with a brand border; a square brand **+** at the end, the same as the Sessions list's +. Only in the Terminal tab; the key bar under the terminal is for phones only.
- **Console project icons** (CON-72): a project's name always comes after its icon (`projectLabel` in `ui.js`: a 14–16px line icon in the project's colour, `--project-*` in `console-tokens.css`, then the name). In ⚙︎ Settings → Projects the icon is a plain icon button that opens a `dialog.modal` picker: a grid of 40px icon tiles in the picked colour, then round colour swatches; the picked tile has a coloured border on `--brand-soft`. No emoji folder (📁) before a project name, except inside a `<select>` option.
- **Console session sections** (CON-129, CON-130): the Sessions page folds by section: Waiting, Active, Console sessions, one per app that made the rest, Others, Out of access; each head is `foldSection()` (`button.sec-head`: chevron, title, count, `aria-expanded`, kept in the browser), on one centre line with the cards' edges. A finished turn, live or read back, is one muted line: ✓ time · tokens · cost · hour.
- **Token history** (CON-73, CON-131): a console page (`#tokens`) of cards: the range, engine and app as chip rows (`role=radio`), a "By app" table (each app's tokens and share, the picked one on `--brand-soft`), the total and each engine (a colour dot, `--engine-claude` amber, `--engine-codex` blue) beside an SVG line chart, a totals grid, a type bar with its legend, and a table by model (a coloured line under each name) or by day. Numbers in page digits.
- **Console settings list** (CON-78, CON-79, CON-80): ⚙︎ Settings is one list like a phone's, never folding cards: accounts on top, then groups of rows in rounded boxes; a row with › opens its page with a back button. An on/off setting is a row with a `.switch` pill at its end and one grey `.note` under its name (CON-47, CON-67). The theme is three small pictures (Light, Dark, System). Sign out is the last row, in red, and asks first. Details: `docs/CONSOLE-UI.md`. A downloaded update that waits shows on the Check for update button, filled, with "installs when idle".
- **Console compact line** (CON-99, CON-101): a compact is one muted `.note.compact` line in the chat, "⏳ Compacting the chat…", replaced in place by "🗜 Chat compacted: 49k → 5k tokens (manual)" (the numbers in an LTR `bdi`, page digits); a chat carried as text gets one "↪ Moved to …" note.
- **Console plugins and project tools** (CON-102, CON-103): Settings › Plugins is a `.rows` list: name, a `.status-pill` (green "Installed", amber "Not installed"), one muted line, then a small GitHub link button and a small primary Install button (busy while it runs; the failure's last lines in a `pre` under it). A project in Settings › Projects shows its plugins in one folded `details.project-tools` row, "Plugins · 3 of 11 on" with a ⌄ (CON-117); open, a small grey label per group (Design, then Code) over a two-column grid of `.chip.tool-chip` toggles (`role=switch`, `aria-checked`): a round mark with ✓ on `--brand` when on, an empty ring when off, the name cut with "…"; a pulsing, disabled chip while its job runs; the failure's last lines in a `pre` under the grid. It stays open across a redraw and never scrolls sideways at 390px.
- **Console session card** (CON-107 to CON-112, A3.1a): title; one state and an outlined time badge; provider, model and account badges of the session itself; PR badges (number and icon, the result in a tooltip); the project signs the far end of the last row, icon outermost. Archive, or Delete once archived. Details: `docs/CONSOLE-UI.md`.
- **Console usage limit** (CON-98): a chat whose account is full has a red (`--bad`) state dot, and after its title a small red note "Usage limit reached · resets 14:30" (page digits); its session card says the same in red instead of the green "active". In the split of a thread beside its main session (CON-329, CON-330) each pane's header has its own usage pill (the app header none); a limited account's pill has a `--bad` border and a clock, its reset in its tooltip, and the title no limit note. Claude's own limit or error message is one red `.note.bad` line in the chat and its history, never a reply bubble (CON-138); a thread stopped by the limit shows the same words, `--bad`, as its card's state (CON-139). `/rename <name>` changes the chat's title at once with an `ok` toast (CON-136).
- **Console questions** (CON-132): Claude's `AskUserQuestion` is never Allow/Deny. The chat gets a `.perm.ask` card (the questions, Answer) and a `dialog.modal.ask-sheet` opens: per question a `fieldset` with the header as a `--brand-soft` pill and the question as its legend, each option a bordered `.ask-option` row (radio, or check box when many; the label, its description as `.note`; `--brand` border on `--brand-soft` when picked), then Other with a 16px text box. Cancel and Send (primary, off until every question has an answer) at the end. Esc keeps the question; the card opens it again. Shown in the console gallery.
- **Console send and message times** (CON-113, CON-114): a sent message stays in the box and the round send button shows the same moving skeleton as the account chip (`.waiting`, `aria-busy`) until the console's ack; a message that did not arrive is one `.note.bad` line. A day-and-hour line (`.time-sep`) sits centered above the first message and after a gap: `--text-small`, `--muted`, no border or background, page digits and calendar; a message's full time is its tooltip.
- **Console threads and model** (CON-119 to CON-124): a thread is a `.thread-card` in the main chat: one rounded button (`--line` border, `--brand` when done, `--warn` with a question or a permission) with the threads line icon on a `--brand-soft` tile, the title over a muted "Working in a thread…" (or its state), and the state with its icon at the end (words hidden under 30em). The home and the Sessions tab show sessions only (CON-126): a session with threads has a Threads icon button (the same size as Archive, its count on the corner) just before Archive; it opens `dialog.threads-sheet`: the session's name with Close on one line, then one `selection-row` per thread with its state. The header's threads button is an icon button with a small round `--brand` count of threads still working. The chat's model is a chip in the bar's second row (`.acct-chip.model-chip`, bot icon, short name; on the default, the model Claude really runs, CON-133); its menu is a `.session-panel` of small `selection-row` rows, the chosen one green. Shown in the console gallery.
- **Console account switch** (CON-95): a picked account shows on the chat's account button in the header with a moving skeleton (as CLI-53, `aria-busy`) until the console confirms it; only then a toast says it switched. No answer: one info toast, one resend, then an error toast and the real account.
- **Console photos** (CON-54): a photo in the console's message box is a 64px square tile (`.attach .tile`, `--radius-s`) that shows the photo at once, its upload percent on a dark cover while it goes up (page digits), and ✕ in a dark round button at its top corner; the bar keeps 8px around its tiles and centres them (other files stay a 📎 name chip). The browser makes the photo at most 1568px on its longest side (JPEG) before it goes up; in a user bubble its photos follow the text, at most 240px, `--radius-s`; a tap (`button.photo`) opens it large in a `dialog.modal` with Close.
- An HTML file is a card (name, size, Open, Download). Open shows it full screen in a frame from the view host (`sandbox="allow-scripts allow-popups"`, SEC-16), with Close, Download and Open in a new tab; on an iPhone a fixed layer inside the safe areas (CLI-90).
- While the bot is offline, a plain bar above the input (red start edge, `--muted` text) says it won't answer now and that messages wait, then show "not delivered". It hides when the bot is online; a suspended bot shows its error instead (CLI-91).
- A pressed inline button shows a moving skeleton; the buttons of its message are locked until the bot answers (CLI-53).
- Bot formatting is drawn from entities, never as HTML: bold, italic, code, spoiler (tap to show), quotes (CLI-54).
- A bot table (REL-68, CLI-179) is a real `<table>` in `.table-scroll`: borders `--line`, cells `--surface`, header `--surface-2`, text `--text`; it scrolls sideways inside the bubble, never the page. The table takes its header's direction, each cell its own; a cell of numbers or times stays left to right.

## Support (SUP-05)

- The icon-only Support bubble appears at the bottom left in Persian and the bottom right in English on login, install guides and dashboard screens. Its translated name is available to assistive technology. The panel opens on the same side. Its viewport-sized dialog captures all input while the panel is open and restores the page scroll on close.
- Use the message field to suggest answers from the FAQ and guides. Expand answers inside the panel and keep Send visible. Show any install context before send.
- A support thread uses the shared `.messages` layout to display the whole exchange in chronological order. Support lists fetch more topic cards as the reader scrolls. In the admin inbox, use a card with the sender, latest message and status. The Development gallery shows the production launcher.

## Toasts
- **Every action the user takes ends in a toast**: saved, created, copied, sent, deleted, and every error. Use `toast(text, kind)` from `client/src/toast.ts`; kind `ok` (green dot), `error` (red dot, stays longer), `info` (grey dot).
- One short sentence, what happened and, if needed, what to do next ("Bot created. Copy the token now.").
- Bottom corner at the end side, above the page; gone after a few seconds or a click. Errors in form fields may also show next to the field.
- The same text is shown once (a new one replaces it), and at most 3 at a time; a new one removes the oldest, so toasts never cover the menu for long (CLI-98).

## Cookie notice (CLI-131, CLI-132)
- A pill at the bottom in the middle (`.cookie-notice`): "We use cookies", then a gear (`cog`, opens `/privacy-preferences`), ✕ (Reject) and ✓ (Accept) as 32px round buttons. Every screen but a bot's chat and the preferences page, until a choice is kept (`dalan.consent`).
- The preferences page is one card: Reject all and Accept all, then Required ("Always on" switch) and Optional (switch, read-only while it is empty). Items open (`details.prefs-item`) to show each cookie or key in monospace and what it keeps. List only what the code really sets (a test checks it).

## Scrollbars
- On a computer: 6px, and clear until the mouse is over the part that scrolls (or the keyboard is in it), like Telegram. A touch screen keeps its own (CLI-100).

## Motion
- Small and fast (under half a second). Nothing moves when the visitor asks for reduced motion.

## Language
- Persian (right to left) and English. Use logical CSS properties only (inline-start, inline-end). Latin names inside Persian text go in `<bdi>`.
- Mirror direction-sensitive layouts in Persian (CLI-101). Use the same centered alignment for symmetric layouts such as the sign-in card. The scroller (`main > .scroller`) is left to right for its scrollbar, so a child narrower than it must push itself to the right in Persian (`margin-inline-end: auto`), like `.page .content`.
- Short, plain words.
- A title, heading, label or button never ends with a full stop (CLI-44). Sentences in paragraphs, notes and toasts keep theirs.
- Persian is a little formal and uses the common word, never a literal translation (CLI-43). Glossary: «بات» (not «ربات»), «اتصال بات» (not «رله»), «برنامه» (not «اپ»), «برنامه‌ی رابط دالان» (not «ایجنت»), «توسعه‌دهنده» for the builder role, «مدیر» (not «ادمین»), «رمز عبور», «جدید» (not «تازه»), «طرح‌ها» (not «پلن»), «گزارش» (not «لاگ»), «پوسته» (not «تم»), «پرسش‌های متداول», «گفت‌وگو». «می‌» and «ها» always with a zero-width non-joiner.
- English text, titles, meta and SEO never name Iran (sanctions, search engines); say "inside the country" or "when outside links are down". Persian may say ایران (CLI-41).

## Login screen (CLI-62, CLI-36, CLI-112)
After ngrok's login card, its principles only (owner, 2026-11-28).
- **Corner**: the round language and theme buttons (36px) in the top corner at the end side, so a visitor picks them before the login.
- **Head**: the Dalan gate (56px) and the name (26px, 700) in the middle, a link home; then one card.
- **Card** (`.login .card`, 400px): 1px `--line`, 12px corners, `--shadow`, 24px inside (20px inline on a phone).
- **Fields** (`.field`): a label (14px, 500) over its box, 6px between them, 16px between fields. Boxes are 44px, 8px corners, `--control-line` border; on focus `--brand` with a visible focus ring.
- **Password**: an eye button inside the box at the end side (shows or hides it; its name says which); "Forgot password?" small and grey at the end of the label's line. There is no reset by email: it opens the SMS login, and the password is set again in Login and security.
- **Buttons**: one solid primary (44px, full width). "or" on a thin line. The other ways (SMS with a phone, email with an envelope, GitHub with its mark, in the order of CLI-36) are equal full-width outline buttons, 44px, 12px apart, weight 500. Back, Send again and the like are small buttons under the primary button, in the middle.
- **Footer row** (`.card-foot`, first card only): on `--bg` under a line, "No account yet?" and a small "Sign up with your mobile number" button (opens the SMS login). The development login is a small button in the card; "Home" a small Back button under it.
- Every icon is drawn in the page (rule 7).

## Login with Dalan (CLI-97, AUTH-41)
- Consent screen (`/oauth/authorize`): the site header, then one card in the app column: "Log in to shop.dalans.ir with Dalan", who is logged in, what the site gets (an id only for it; the name), an email tick box (off) only when the site asks for email, the line "never your phone", then Allow (primary) and Deny. A visitor logs in first and comes back to the same address. A bad site or return address is an error card with Home, never a redirect.
- My apps: a "Login with Dalan" card under the sites, one block per site: the OpenID Connect switch, then the client id and discovery address (`dl.facts`), the secret once in a code block with Copy, "New secret" (asks first); and the switch "Visitors log in with Dalan first" with one grey line about the headers. Turning a switch off asks first when it cannot be undone.
- Login and security: a "Sites you allowed" card, one row per site with Remove (asks first).

## Setup flow (CLI-111)
The bot and site guides (`/guide/bot`, `/guide/site`) are one page of numbered steps, after ngrok's "get started" (its principles only, owner 2026-11-28). The person may set it up on a board with no screen, so the page watches the device for them.
- **Steps** (`ol.flow`, `flow()`): every step on the page at once, never folded. A 40px number circle at the start side, a 2px `--line` down to the next number, the title (20px, 600) beside the number, then the step's parts.
- **Picker** (`.picker`, `picker()`): a list of choices at the start of the step, its pane beside it (240px : the rest); under each other on a phone, where the choices become wrapped pills. Groups have a small grey title (Python, Node.js, .NET). The chosen one has `--brand-soft` and a tick at the end. Libraries only; systems use the system picker.
- **System picker** (`.os-row`, `osPicker()`, CLI-135): wherever a command changes by system. A row of round 44px icon-only buttons (40px under 480px), after ngrok's: Linux (Tux), Raspberry Pi, Windows, macOS (Apple), Docker, each the system's own filled mark (drawn in the client, rule 7); the name is the tooltip and `aria-label`. The chosen one is filled (`--surface`, a line and a soft shadow). A system with no mark (Kiri) is under a round "…", which shows its name while chosen. The visitor's system is chosen first.
- **Command pill** (`.pill-line`, `commandPill()`, CLI-135): one dark round pill: `$` (or `>` for PowerShell), the words in terminal colours, an eye for a secret, a round Copy icon.
- **Command** (`.command-line`, `command()`): one line of code in the dark box, Copy (glyph and word) outside it at the end; a long line scrolls inside the box. A key or token shows as 24 dots until the eye inside the box is pressed; Copy always copies the real one. A sample program uses the bigger `.code` block, lines kept.
- **Waiting** (`.waiting`, `waiting()`): a box with a turning ring and "Waiting for your app (bot) to come online…", asked again every 3 seconds while on the page. Online: the box turns `--brand-soft` with a `--brand` border, a tick in a green circle, and the name with its address or "Open the chat". Still and dashed with reduced motion.
- **Traffic** (`.traffic`, `trafficTable()`): Time, Client IP, Method, Path, Status, Duration; newest on top; 4xx status in `--amber`, 5xx in `--danger`; empty: one grey line "Requests to your app show up here, live."
- A step that needs something first (log in, become a builder, make a bot) shows one line and one primary button for it, in its place.
- **Mode switch** (`.mode-switch`, `modeSwitch()`, CLI-149): above the steps, "Step by step" | "With AI" (sparkle), two halves of one rounded box, the chosen one raised on `--surface`; full width under 480px. With AI is `?mode=ai`; the made token, key and choice stay.
- **Pick or make** (`.chooser`, `chooser()`, CLI-147): the builder's bots or sites as one bordered list, 60px rows (icon with its light, name, `@username` or address), "+ New …" last with a dashed circle; the chosen row `--brand-soft` with a tick. Nothing chosen at first; with none, the form at once. Never a `<select>` with a "Choose…" item.
- **Prompt** (`.code.prompt`, `promptBox()`, CLI-149): the ready prompt in the dark block, in the language's font and direction, Copy at the top end. Never a token or key in it.
- **Own domain** (`domains.ts`, CLI-157, CLI-161): a DNS record is its type as a grey badge, its name with a small Copy button, then its value as a `command()` line. On an app's page each domain is a bordered block: host, state badge (`.badge.ok` Active, `.badge.off` Waiting, `.badge.failed` Failed), the reason in plain words, the records while it waits, then Check, Step-by-step guide and Delete. The guide's last step is the `.waiting.checks` box: one line per part (TXT, pointer, HTTPS) with a dashed circle or a green tick and the reason under it, "Check now" under them; it asks after 5 seconds, then 1.5 times slower up to a minute, only while the tab is visible. All done: a big tick, "Your domain is active" and the link.
- **Never move the page** (`keepPlace()`, owner 2026-12-01): a press redraws the flow, but the step pressed in stays at the same place on the screen and the focus goes back to the same control. A field that opens takes the focus without a scroll.

## Login guide as a stepper (CLI-64, CLI-66, CLI-102)
- The login guide is a list of step cards (`ol.stepper`). The step to do now is open, with Back and Next. A step already done is green with a check and "Done", closed, and opens on a press.
- On a computer (960px and wider) the guide uses the page width (CLI-102): the step names are a list at the start side (300px), and the open step is one big card beside it with its title on top. One step is always open there. Below 960px the cards stay one under another, as wide as the page.
- A step the server cannot know is done by Next.
- A visitor on the site guide sees only "Log in first" and a Log in button; after the login the same address shows the flow (CLI-63, CLI-66).

## Navigation and phone (CLI-68, CLI-69)
- Going to another address scrolls to the top; an address with a #part goes to that part. Back and Forward keep the browser's place.
- The viewport is scale 1 and pinch zoom stays; every field is 16px or more, so a phone never zooms on focus.
- Examples never name a personal or company project: `mysite` and `shop` (CLI-67).

## Account: link and merge (CLI-70)
- A way to log in that is not set shows its "Set up" or "Link" action on its method card; the merge card (below) shows on Login and security.
- After the proof finds another account, the merge card comes first: the question, one line per account (what it has, whether it stays), a note, then "Merge" (primary) and "Cancel" (plain). A refusal shows its reason and no "Merge" button.

## Dashboard (CLI-81 to CLI-83, CLI-92)
- **One frame** for every signed-in page but a bot's chat, at `/dashboard/...`: the settings frame below with four groups: Workspace (Chats, My bots, My apps, for every user), Account, Building (Access keys, only for a builder or an admin), and Admin (only for an admin: Overview, Requests, Users, Bots, Messages, Settings, Access log, Audit log, Backup). Every page is listed in `docs/PAGES.md`. The old addresses (`/chats`, `/bots`, `/apps`, `/account/...`, `/admin`) move there in the page. An admin address for anyone else shows "Not found". Wide screens use a dashboard frame up to 1160px, with a divider at the inline end of the side menu.
- **Workspace pages** keep their own screen and title row inside the frame.
- **Overview** (`.stats`): a grid of cards, each one big number, its name and a grey line, a link to its page.
- **Admin settings**: grouped by service; each a setting row with the name and help in the page language, the key small and grey, the control with its unit and range, "Changed" (with the start value) and Reset, "Needs restart"; a search box on top; a risky setting asks with the old and new value.
- **Second factor** (`.card.totp`): Set up shows the QR on a white square, the key to copy and a code box; then the recovery codes once in two columns, with Copy and Download. An admin has no Turn off; until it is on, the admin pages show only this card.

## Charts (CLI-114)
- **Site statistics** sit under the Overview cards: the title and a range (`.segments`: 7, 30 or 90 days, the chosen one `aria-pressed` with the `--brand-soft` look); a card per number (`button.card.stat`: the range total big, "Today N · All time M" grey); the chosen card is the charted one; then the chart card and the top pages card; one grey line on what is kept.
- **Bar chart** (`chart.ts`): inline SVG, no library (rule 7). One series in `--brand`, no legend (the card's title names it); a 2px gap between bars, 4px round tops, square feet on a 1px base line; a 0 day is a 1px `--line` mark. Only the top value is written, small and grey at the start; no grid. Hover lights the bar in `--text` and shows a dark tip "day: number"; the hit area is the whole column. A screen reader gets a text summary (`figcaption.sr-only`). In Persian the picture is mirrored, so time runs from the right.
- **Top pages** (`ol.top-pages`): path in monospace and its number at the end, over a `--brand-soft` bar of its share of the most visited page. Widths are set through `element.style`, never a `style` attribute (the CSP blocks it).
- **Start funnel** (`ul.funnel`, CLI-115): a 40px bordered row per step over a `--brand-soft` bar of its share of the joined users: the step's name, its number (bold), and the drop from the step before (grey, `−52%`, written left to right). Each row but the last is a button that lists, under the funnel, the users who stopped there (`.rows`, the name opens their page (`a.row-open`), contact, joined).
- Dates in the page's calendar (CLI-79); numbers with `language.number`.

## Settings (CLI-77, CLI-78)
- **Settings frame**: the site header on top; under it a side menu (184–224px, at the start side) and the section (up to 880px). Below 760px there is no side menu: `/dashboard` is the menu list, and each page starts with the Dashboard Back button.
- **Sections**, one address each: Profile, Login and security, Notifications, Preferences (group Account); Access keys (group Building, only for an approved builder or an admin). There is no Builder page: My bots and My apps show a user who cannot build yet the next step (CLI-23). A new section is one entry in `settings/model.ts` and one in `settings/index.ts`.
- **Side menu**: group titles as `.label` (CLI-76), items as 36px rows with an 18px icon and the name; the current item has `--brand-soft` background; hover has a light `--line` background. On a phone: 48px rows with a › at the end.
- **Breadcrumb**: small grey text, `Dashboard › <section>`, no link (the side menu is beside it). Not shown on a phone, where the page starts with the Back button "Dashboard".
- **Section head**: the title (`--text-title`) and one grey line under it that says what the section holds.
- **Setting row** (`.setting-row`): two columns, 1 : 1.4; start: the row title (16px, 600) and its help (14px grey); end: the control, then its button under it. Rows are split by a 1px `--line`; 32px between rows. Below 760px one column.
- **Row button**: plain by default; primary only while the value changed (so a page never shows five green buttons at once).
- **Status badge** (`.badge.ok`, `.badge.off`): small round-cornered tag; ok is `--brand-soft` with `--brand` text and a check; off is `--line` with `--muted` text.
- **Method card** (`.method.card`): a card per login way: icon, name and badge at the start; the action at the end; under them the details (the email address) as a small row on `--bg`.
- **Radio card** (`.radio-card`): a card with a radio, a small picture and a name; the chosen one has a `--brand` border and `--brand-soft` background. Used for theme, language and calendar (its picture is today's date in that calendar); a choice applies at once.
- **Danger card** (`.card.danger`): a card with a `--danger` border tint, a title, the text, and a plain button with `--danger` text. Every button in it asks first. Profile's "Delete my account" (AUTH-36) is one.
- **Sessions list** (`ul.sessions`, AUTH-35): in Login and security; a row per session: browser · system, "This device" badge, the address and last use, End; "Log out other devices" in the card's row.
- **Admin table** (`table.admin-table` in `.table-wrap`, CLI-93): Users and Bots are tables of everyone, newest first, with the search above and More below. Grey header row, a 1px `--line` between rows, the row lights up on hover and opens its page (`/dashboard/admin/users/{id}`, `/dashboard/admin/bots/{id}`). A suspended row is grey with a badge.
- **Detail page**: the Back button "Users", a card with the name, the facts (`dl.facts`: grey names, values) and the actions; under it the related rows (a user's bots, a bot's owner as a small button).
- **Empty state** (`.empty`, small panels and tables): centred 32px grey icon, a short bold line, one grey line that says how it fills. A list page uses the big `.empty-state` (see "List pages").
- **Grouped menu** (the user menu, and later menus): a head with the name and, in grey, the phone or email; items are 40px rows with an 18px icon; a 1px `--line` between groups; Log out last, alone. Groups: (My bots, Chats, My apps), (Dashboard), (Log out). Dashboard opens `/dashboard` for everyone (CLI-78).
- Icons are `glyph(name)` in `client/src/icon.ts`, inline SVG, 24 by 24 grid.
- **Colored titles** (CLI-94): the accent line of a big public title is `--rainbow` (five colours, its own set in the dark theme) as text, moving slowly (8 s loop); still with reduced motion; from the right in Persian.
- **Long press** (CLI-52): on a touch screen, half a second on a message with no move opens its menu (Reply, Copy); messages have no system text menu there.
