## ADDED Requirements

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
