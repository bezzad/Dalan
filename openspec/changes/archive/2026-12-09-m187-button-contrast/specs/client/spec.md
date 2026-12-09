## ADDED Requirements

### Requirement: CLI-185 Every button can be read
The words of every button and link button SHALL have a contrast of at least 4.5:1 against the colour behind them, on every page, in both themes and both languages. A primary link button on a public page SHALL keep its green background.

#### Scenario: Get started on the guide, dark theme
- **GIVEN** the guide `/guide` in the dark theme on a phone
- **WHEN** it opens
- **THEN** "Get started" is dark words on a green button, readable

#### Scenario: A change that clears a button's background
- **GIVEN** a rule that makes a primary button transparent
- **WHEN** CI runs the browser tests
- **THEN** `contrast.spec.ts` fails and names the button and its ratio
