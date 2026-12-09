## ADDED Requirements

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
