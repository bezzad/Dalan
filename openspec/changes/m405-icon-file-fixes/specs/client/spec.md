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
