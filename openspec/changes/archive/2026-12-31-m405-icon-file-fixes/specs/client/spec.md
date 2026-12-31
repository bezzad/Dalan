## MODIFIED Requirements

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
