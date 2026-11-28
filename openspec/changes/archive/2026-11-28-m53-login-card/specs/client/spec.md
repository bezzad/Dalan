## ADDED Requirements

### Requirement: CLI-112 The login card after ngrok
The login screen SHALL follow ngrok's login card, its principles only (owner, 2026-11-28): the gate and the name above one bordered card; a label over each box with the same space; a password eye and "Forgot password?"; one solid primary button; "or" on a line; the other ways (CLI-36) as equal full-width outline buttons; a footer row to sign up; language and theme in the top corner at the end side. Fonts stay in the page (rule 7).

#### Scenario: The first card
- **WHEN** a visitor opens the login screen in Persian and in English, on a computer and on a phone
- **THEN** the gate and the name are above the card, the card has one primary button, the labels sit over their boxes with the same space, the three other ways are as wide as the primary button and as tall as each other, and nothing scrolls sideways

#### Scenario: The eye
- **WHEN** the visitor presses the eye in the password box
- **THEN** the password shows and the eye (inside the box, at the end side)'s name says "Hide password"; another press hides it again

#### Scenario: Forgot password and Sign up
- **WHEN** the visitor presses "Forgot password?" (at the end of the password label's line) or the footer row's "Sign up with your mobile number"
- **THEN** the SMS login opens without the footer row, and Back returns to the first card with it

#### Scenario: Theme before the login
- **WHEN** a visitor presses the theme button in the top corner
- **THEN** the page turns dark (or light) and the choice is kept (CLI-35)

#### Scenario: The second factor
- **WHEN** a login needs the code (CLI-92)
- **THEN** the card shows the code box under its label and "Don't ask on this device", with no footer row
