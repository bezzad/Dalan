## ADDED Requirements

### Requirement: CLI-170 Every link is a button
Every `<a>` of the web app and the public pages SHALL be a link button (`a.button` with a variant of `docs/UI.md` "Buttons and links") or one of the listed parts: a menu item (`a.nav`, `a.item`), a whole row (`a.line`, `a.row-open`), a whole card (`a.card`), the logo (`a.home`) or the cookie gear (`a.round`). No button SHALL look like text (`button.link` is gone). Nothing SHALL be underlined but the text of a bot's own message (CLI-54). A sentence SHALL NOT hold a link; the button comes after it.

#### Scenario: A new bare link
- **GIVEN** a change that adds `h("a", { href: "/apps" }, "My apps")`
- **WHEN** CI runs the client tests
- **THEN** the test fails and names the file and line

#### Scenario: Another site
- **GIVEN** an online app `mysite`
- **WHEN** its page shows the address
- **THEN** it is a small plain button with `https://mysite.<sites domain>` left to right and the ↗ glyph, opening a new tab

### Requirement: CLI-171 Back is one button
Back SHALL be `backButton()`: a plain button (small in a title row) with an arrow to the start side, mirrored in Persian, and the word. A page SHALL NOT write "‹ Back" or a text-only Back. `docs/UI.md` and `CLAUDE.md` SHALL hold the rule, so every session reads it.

#### Scenario: Dashboard on a phone
- **GIVEN** a phone 360px wide on `/dashboard/notifications`
- **WHEN** the page opens
- **THEN** it starts with the Back button "Dashboard" (arrow and word), not a green text link
