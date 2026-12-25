## ADDED Requirements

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
"New site or game" SHALL open a form on the same page: kind, address, a picture, and in Persian and in English the name, the short line and the picture's text; Edit SHALL open it with the entry's values. The browser SHALL draw a chosen picture on a canvas of the public card's size (1088 by 600), show it before it is saved and send that new picture, so no metadata goes with it. A refusal SHALL be told in the page language and the form SHALL keep its values.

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

## MODIFIED Requirements

### Requirement: CLI-29 Showcase form and review
In "My bots" each bot SHALL have a showcase part: its state (not listed, waiting for review, listed, refused), a form for description and category, an icon picker, and a "leave the showcase" button. It SHALL say that every change waits for review. The admin's Requests page (CLI-118) SHALL have the pending entries (icon, name, username, description, category) and approve and refuse buttons.

#### Scenario: State names
- **WHEN** a bot with no entry, a pending, a listed and a refused entry are drawn
- **THEN** they say "not listed", "waiting for review", "listed" and "refused"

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

### Requirement: CLI-197 Public site previews in the showcase
The sites of ADM-36 SHALL share a “Sites” / “سایت‌ها” heading and games a “Games” / “بازی‌ها” one, apart from bots and sign-in apps, in the server's order. A card SHALL show only a picture of the public home page from Dalan's own address with size and alt text, the name, a short line and one external button (new tab, no referrer or opener): a site's shows its address without `https://`, a game's “Play” / «شروع بازی». Cards SHALL have no labels, badges or hosting claims. Every text SHALL be drawn as text, never as HTML.

#### Scenario: Two sites with different hosts
- **WHEN** a visitor opens the showcase in Persian or English in either theme
- **THEN** Levelwise and Hubertus Pilates appear as equal cards in the same Sites section with no labels or badges
- **AND** the cards share edges on a phone, fit at 320px without sideways scrolling and align side by side on desktop

#### Scenario: A game
- **WHEN** a visitor opens the showcase
- **THEN** Valorians appears under Games with the same card as a site, and its button opens `https://valorians.ir`

#### Scenario: No eligible previews
- **WHEN** there is no entry of a kind
- **THEN** that section is absent and bots and valid sign-in integrations remain available
