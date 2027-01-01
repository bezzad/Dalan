## MODIFIED Requirements

### Requirement: CLI-06 Sync on open and on reconnect
When a chat is opened the client SHALL load the newest messages. Each time the event stream opens again the client SHALL ask for the messages after the highest `version` it has seen in that chat, and SHALL ask again while a full page (`sync_page_size`, REL-18) or a page with `more` (REL-86) comes back. A page with `more` SHALL NOT count as the start of the chat. A live message that arrives during a sync SHALL NOT make the sync skip older changes.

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

#### Scenario: A page cut by its size
- **GIVEN** `sync_page_size` is 100 and an answer has 9 messages and `more` true
- **WHEN** it comes for an open, for older messages and for a sync
- **THEN** the chat still offers older messages, and the sync asks again

#### Scenario: Live message during a sync
- **GIVEN** the highest version on the device is 7 and a sync is running
- **WHEN** a message with version 12 arrives live before the sync answer
- **THEN** the sync still asks after 7 and the changes 8 to 11 are not lost

#### Scenario: Live message for a chat that is not open
- **GIVEN** a chat that was never opened on this device
- **WHEN** a live message arrives for it and the chat is opened later
- **THEN** the client loads the newest messages of that chat

### Requirement: CLI-229 Icons on chat buttons
An inline or reply button whose key has an SVG in the `icons` of its own message (REL-82) SHALL show it before its text, at the start of the button's direction, and never mirrored, cut or stretched. Height, equal widths, the ↗ mark and the press in progress (CLI-53) SHALL stay as without an icon. Until the picture is ready the button SHALL show its text, and with no picture only its text (CLI-234), never an empty button.

#### Scenario: Colours
- **GIVEN** icons with `currentColor` on a plain, `success`, `danger` and `primary` button
- **WHEN** the chat is shown in light, in dark and with forced colours
- **THEN** each icon has its button's text colour (CLI-233), and a change of theme changes it with no request

#### Scenario: Both keyboards
- **GIVEN** two messages that use the key `r` for two different SVGs
- **WHEN** the chat shows their inline buttons and the reply keyboard of the newer one
- **THEN** each button has the drawing of its own message

#### Scenario: Direction
- **WHEN** a button has a Persian text, and another an English one, in either page language
- **THEN** the icon is at the right of the Persian text and at the left of the English one

#### Scenario: Missing or failed
- **WHEN** the key has no SVG in the message, or the SVG is broken
- **THEN** the button shows its text with no empty place, and works

#### Scenario: Edited live
- **GIVEN** a shown button with an SVG
- **WHEN** an edit brings another SVG, then an edit brings the button with no icon
- **THEN** the button shows the new drawing, then only its text, and keeps the focus

#### Scenario: Wide and tall
- **WHEN** an SVG is three times as wide as high, and another three times as high as wide
- **THEN** each is whole, in its own shape, in the middle of the icon's place

#### Scenario: Same rows
- **GIVEN** a keyboard with rows of 5, 4 and 3 buttons, some with icons, at 320 and 1280 pixels
- **WHEN** the chat is shown
- **THEN** the buttons of a row have one height and one width, nothing scrolls sideways, and icon and text share a centre line

#### Scenario: Room for the text after removal
- **GIVEN** a short message with three inline buttons, two with `icon_only` and a broken SVG, with the texts `Refresh` and `پسندیدن`
- **WHEN** the chat is shown at 320 and 1280 pixels
- **THEN** each text fits on one line, in the same row width as with the pictures

## ADDED Requirements

### Requirement: CLI-232 Any usual SVG file shows
An SVG SHALL look on the button as the browser draws the file itself: shapes, `<style>` and classes, gradients, patterns, masks, clips, filters, symbols, text in a system font and embedded pictures. An XML prolog, comments, a plain DOCTYPE and the data of editors SHALL NOT matter. A missing `xmlns` or `xmlns:xlink` SHALL be added. A missing `viewBox` SHALL be made from `width` and `height` when both are plain numbers or in one unit.

#### Scenario: Icon sets
- **WHEN** buttons have unchanged files of Lucide, Tabler, Bootstrap Icons, Material Symbols, Heroicons and Simple Icons
- **THEN** each one shows

#### Scenario: Files of editors
- **WHEN** buttons have files saved by Inkscape, Illustrator and Figma with a DOCTYPE, `<style>` classes, a gradient, a mask and a filter
- **THEN** each looks like the same file opened in the browser, at 20 and at 200 pixels

#### Scenario: Written by hand
- **WHEN** the SVG is `<svg viewBox="0 0 24 24"><path d="M4 12h16"/></svg>` with no `xmlns`, and another has `width="48px" height="24px"` and no `viewBox`
- **THEN** the first shows, and the second shows whole with a shape of 2 to 1

### Requirement: CLI-233 Colours of an icon
`currentColor` in an SVG SHALL be the colour of the button's text, in both themes, every `style` (CLI-13) and forced colours, and SHALL follow a change at once, with no request. A colour written in the SVG SHALL stay as it is. In an SVG that names no colour at all, what the browser would fill black SHALL have the colour of the button's text. Masks and clips SHALL NOT count as named colours, and SHALL work as before.

#### Scenario: currentColor
- **GIVEN** an open chat with a Lucide icon
- **WHEN** the theme changes to dark, and then forced colours go on
- **THEN** the icon on the same button has the new text colour each time, with no reload

#### Scenario: A logo
- **WHEN** an SVG has paths with `#EA4335` and `#4285F4`, one path with no colour, and `fill="black"` on another
- **THEN** in both themes the first two have their colours and the other two are black

#### Scenario: No colour at all
- **WHEN** an SVG of Simple Icons, or one whose only colour word is `fill="none"`, is on a button in the dark theme
- **THEN** it has the colour of the button's text

#### Scenario: Two colours with one of the text
- **WHEN** an SVG has `stroke="currentColor"` and a dot with `fill="#f00"`
- **THEN** the line follows the text and the dot stays red

#### Scenario: A mask
- **GIVEN** an SVG with no colour outside its mask, and a mask with a white and an uncoloured shape
- **WHEN** it shows in the dark theme
- **THEN** it has the text colour and the same parts are cut out as in the light theme

### Requirement: CLI-234 A bad icon is the button's text
When the key has no SVG, or the SVG cannot be read, is refused (SEC-21) or is not drawn by the browser, the button SHALL show its text with no empty place, also with `icon_only`, and SHALL work. Another button SHALL NOT change. The browser's console SHALL have one line for each bad SVG of a chat with the button's text and the reason in English, so the developer of the bot can find it; the page SHALL show no error and no toast.

#### Scenario: Broken
- **WHEN** buttons have a cut SVG, HTML that starts with `<`, `<svg>` with a tag that is not closed, a path of a file as a key, and a key that is not there, each with `icon_only`
- **THEN** each shows its text and a press reaches the bot

#### Scenario: Said once
- **GIVEN** a broken SVG on 10 buttons
- **WHEN** the chat is drawn five times
- **THEN** the console has one line for it, with the text of a button and the reason

#### Scenario: Names of the language
- **WHEN** a button has the key `constructor` or `__proto__` and the message has no such icon
- **THEN** it shows its text

### Requirement: CLI-235 An icon is prepared once
The client SHALL keep prepared drawings in memory by the SVG's text and the colour, so the same SVG is not worked on again, and SHALL NOT write them to a store of the browser. Together they SHALL have a fixed limit; the one not used for the longest time leaves first. A logout or an ended session SHALL drop all. Icons SHALL need no request, so they show offline. The cache `dalan-button-icons` of the old way SHALL be deleted from the browser by the new service worker.

#### Scenario: Once
- **GIVEN** 100 messages with the same 12 icons
- **WHEN** the chat is opened, left, opened again and gets a live message
- **THEN** each SVG was cleaned once

#### Scenario: Offline
- **GIVEN** two open chats with icons, then no network
- **WHEN** the user goes from one to the other and changes the theme
- **THEN** every icon shows, in the new colour

#### Scenario: More than the limit
- **WHEN** a chat shows more drawings than the limit holds
- **THEN** every button still has its icon, and what is kept stays under the limit

#### Scenario: Logout
- **WHEN** the user logs out
- **THEN** no drawing is kept in memory

#### Scenario: The old cache
- **GIVEN** a browser with the cache `dalan-button-icons` of m404
- **WHEN** the new service worker starts
- **THEN** that cache is gone, the other caches stay, and a path under `/button-icons/` is no longer handled apart

### Requirement: CLI-236 Moving icons respect the visitor
An animated SVG SHALL move on the button as in the browser. When the visitor asks for reduced motion, it SHALL stand still, whether it moves by its own elements or by CSS, and a change of that wish SHALL work at once.

#### Scenario: Reduced motion
- **GIVEN** an SVG with `<animateTransform>` and another with a CSS animation
- **WHEN** the chat is shown with no wish, then with reduced motion
- **THEN** both move first, then both stand still and still show

## REMOVED Requirements

### Requirement: CLI-227 Button icons on the bot's page
**Reason**: the owner's order of 2027-01-01: no panel for icons.
**Migration**: put the SVG in the bot's message (REL-79). The card and its texts leave the bot's page.

### Requirement: CLI-228 Add and edit an icon
**Reason**: there is no upload.
**Migration**: change the SVG file in the bot's own project.

### Requirement: CLI-231 Saved icons
**Reason**: no list and no picture address; the SVG is in the message.
**Migration**: CLI-235 keeps prepared drawings in memory and deletes the old cache.
