## MODIFIED Requirements

### Requirement: CLI-40 Tunnel for an unknown address
An address the site does not know SHALL show a "not found" page instead of the landing page: the site header, a picture of a tunnel of Dalan arches with a light and 404 at its end (۴۰۴ in Persian, 404 in English), one short sentence and a button to the home page. The picture SHALL be drawn in the page (rule 7) and follow the text colour of the theme. The tunnel SHALL have shaded arches receding towards a visibly closed door, a mint light and a floor reflection. The page SHALL keep the selected light or dark theme, with a soft brand-coloured halo and a rounded primary Home button.

#### Scenario: Unknown address
- **WHEN** a visitor or a logged-in user opens `/no-such-page`
- **THEN** the page is "not found", with the tunnel and a button to `/`

## ADDED Requirements

### Requirement: CLI-173 An unknown bot name is the not-found page
When `/@name` has no bot (`bot_not_found`), the screen SHALL show the same not-found page as CLI-40, with its title, the sentence "No bot with this name was found." and the button to the home page, under the chat header. It SHALL NOT show an empty chat with an error line.

#### Scenario: No such bot
- **WHEN** a user opens `/@mofid` and no bot has that name
- **THEN** the screen shows the tunnel, the bot sentence and a button to `/`, and no message box
