## ADDED Requirements

### Requirement: CLI-179 Tables in messages
The client SHALL draw a `table` entity (REL-68) as a real table instead of its plain lines: row 0 as header cells, each cell drawn with CLI-54 (text nodes only). Each cell SHALL take the direction of its own text, so a Persian cell is right-aligned; a cell with no letters (numbers, times, dates) SHALL stay left-to-right. A column's `align` SHALL set its alignment, else the cell's start. On a screen narrower than the table, the table SHALL scroll sideways inside the message and the page SHALL NOT. Colours SHALL come from the design system (`docs/UI.md`), and the cell text SHALL meet 4.5:1 contrast in the light and the dark theme.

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
