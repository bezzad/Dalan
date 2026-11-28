## MODIFIED Requirements

### Requirement: CLI-30 Access keys and ready prompt
For an approved builder or an admin, the account SHALL have a part for AI assistants (`#keys`): the keys (name, made, expires) with delete, a form that makes a key and shows it once with Copy, and a ready prompt to copy. "My bots" and "My apps" SHALL NOT show it or link to it: Access keys is in the dashboard side menu (owner, 2026-11-28). The prompt SHALL name the site and Bot API addresses from the public settings (ADM-15), `/llms.txt`, the MCP door and the CLI, and SHALL never hold a key.

#### Scenario: Ready prompt
- **GIVEN** the public settings say site `https://dalanet.ir` and Bot API `https://api.dalanet.ir`
- **WHEN** the ready prompt is made in Persian and in English
- **THEN** it has `https://dalanet.ir/llms.txt`, `https://dalanet.ir/api/mcp`, `https://dalanet.ir/dalan.mjs` and `https://api.dalanet.ir`

#### Scenario: In the account
- **GIVEN** an approved builder
- **WHEN** the account screen opens
- **THEN** it shows the AI assistants part with the keys, the form and the ready prompt

#### Scenario: Not a builder
- **GIVEN** a user who is not an approved builder or an admin
- **WHEN** the account screen opens
- **THEN** there is no AI assistants part

#### Scenario: My bots
- **WHEN** an approved builder opens "My bots"
- **THEN** it shows only the bots: no keys, form, prompt or link to Access keys

### Requirement: CLI-77 Settings area
The account screen SHALL be a settings area: a side menu and one section per page, each at its own address: `/account/profile`, `/account/security`, `/account/notifications`, `/account/preferences`, `/account/builder` (only the CLI-23 state, for every user; no ways to pages that the side menu has) and `/account/keys` (only an approved builder or an admin). `/account` SHALL open Profile at 760px and wider, and the menu list below. A section page SHALL show a breadcrumb, a title, a description and rows.

#### Scenario: Desktop
- **WHEN** a user opens `/account` in a 1280px wide browser
- **THEN** the side menu shows the Account group, the current item is Profile, and the page shows `Settings › Profile` with the username, phone and email rows

#### Scenario: One address per section
- **WHEN** the user picks "Login and security", then presses Back
- **THEN** the address was `/account/security`, and Back shows Profile again

#### Scenario: A row's button
- **WHEN** a row's value is changed
- **THEN** its button is primary, and plain again when the value is as saved

#### Scenario: Builder group
- **GIVEN** a user who is not an approved builder or an admin
- **WHEN** the settings area opens
- **THEN** the Building group has only Builder, with the request button, the waiting note or the phone note (CLI-23), and `/account/keys` opens Profile

#### Scenario: Builder section
- **GIVEN** an approved builder who is an admin
- **WHEN** Builder opens
- **THEN** it shows only the builder state, with no buttons to My bots, My apps or Admin (the side menu has them)

#### Scenario: Login methods
- **GIVEN** a user with a password and a phone, no email and no GitHub
- **WHEN** Login and security opens
- **THEN** Password and Phone show "Connected", Email and GitHub show "Not connected" with "Set up" and "Link"

#### Scenario: Preferences
- **WHEN** the user picks "Dark" or "English" in Preferences
- **THEN** the theme or the language applies at once, and that radio card is the chosen one

#### Scenario: Phone
- **WHEN** `/account` opens on a 360px phone
- **THEN** it shows the menu as a list of rows; picking Notifications opens `/account/notifications` with "‹ Settings" at the start

#### Scenario: Quiet buttons
- **WHEN** the Profile page opens
- **THEN** no button on it is primary; after the username is changed, its "Save" is primary
