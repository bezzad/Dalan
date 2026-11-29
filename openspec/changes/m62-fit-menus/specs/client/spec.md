## ADDED Requirements

### Requirement: CLI-124 Menus open inside the screen
Every drop-down menu (`details.menu`: Documentation, the bell, the user menu) SHALL open inside the screen with an 8px margin, in right-to-left and left-to-right. When its panel would cross an edge, it SHALL move back in; it SHALL never be wider than the screen less 16px. Menu lines SHALL be short: the Documentation menu says "Bot guide", "Site guide", "Login with Dalan" and "For AI (llms.txt)" (Persian "هوش مصنوعی (llms.txt)"), not the long titles of the guide pages.

#### Scenario: Persian phone
- **GIVEN** a 390px wide phone in Persian and the Documentation button left of "New bot"
- **WHEN** the menu opens
- **THEN** its panel starts at 8px or more from the left and ends at 8px or more from the right of the screen

#### Scenario: Short lines
- **WHEN** the Documentation menu of `/bots` is shown in Persian or English
- **THEN** each line is at most 24 characters long
