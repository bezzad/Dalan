## ADDED Requirements

### Requirement: CLI-128 Pages fit the edges of the screen
Every screen SHALL keep its content out of the status bar, notch and home bar with the safe-area insets, in a browser and in the installed app. The top SHALL be 12px under the top inset, the bottom the larger of 12px and the bottom inset. In the installed app on iOS the top SHALL get 16px more, clear of the iOS blur. The `theme-color` SHALL be the page background of the current theme.

#### Scenario: Installed app on an iPhone
- **WHEN** a user opens a bot chat in the app installed from the Home Screen of an iPhone
- **THEN** the header starts below the status bar and its blur, and the composer sits just above the home bar with no extra gap

#### Scenario: A phone without insets
- **WHEN** the page opens on a phone or computer with no notch and no home bar
- **THEN** the page looks as before: 12px at the top and the bottom

#### Scenario: Theme colour
- **WHEN** the user switches to the dark theme
- **THEN** the browser and system bars turn the dark page colour
