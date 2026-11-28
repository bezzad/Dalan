## MODIFIED Requirements

### Requirement: CLI-19 Bot status line
The bot's details (CLI-115) SHALL show "online" when the bot is online, else "last seen" with the time in words ("just now", "N minutes ago", "N hours ago", or the date), else nothing for a bot never seen. The client SHALL ask again every `status_refresh_seconds` (REL-18) while the chat is open.

#### Scenario: Last seen
- **GIVEN** a bot offline whose `last_seen` is 5 minutes ago
- **WHEN** the status is drawn in English
- **THEN** it reads "last seen 5 minutes ago"

#### Scenario: Persian
- **WHEN** the same status is drawn in Persian
- **THEN** it uses Persian words and digits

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

## ADDED Requirements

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
In the chat's message bar, one line of text in the box and every button beside it (commands, attach, keyboard, send, voice) SHALL have the same height (`--compose-row`, 44px), so the middle of each button is the middle of the box. When the box grows past one line, the buttons SHALL stay their size at its bottom.

#### Scenario: One line
- **WHEN** the chat opens on a phone or a computer, in Persian or English
- **THEN** the middle of the first and the last button is within 1px of the middle of the box
