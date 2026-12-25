## ADDED Requirements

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

## MODIFIED Requirements

### Requirement: CLI-211 The form of a showcase site or game
"New site or game" SHALL open a form on the same page: kind, address, the pictures (CLI-214), and in Persian and in English the name, the short line and the picture's text; Edit SHALL open it with the entry's values. The browser SHALL draw a chosen picture on a canvas of the public card's size (1088 by 600), show it before it is saved and send that new picture, so no metadata goes with it. A refusal SHALL be told in the page language and the form SHALL keep its values.

#### Scenario: A new site
- **WHEN** the admin fills the form with a photo of any size and saves
- **THEN** the picture that is sent is 1088 by 600, the form closes, the site is last in Sites and a toast says it was added

#### Scenario: A refused address
- **WHEN** the server refuses the address
- **THEN** an error toast says that the address must start with https and the form keeps every value
