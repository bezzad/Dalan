## MODIFIED Requirements

### Requirement: CLI-39 My apps
"My apps" (`/dashboard/apps`) SHALL list a builder's sites, each row only name, address and online or offline, refreshed every 10 seconds; the row SHALL open the app's page (CLI-140). The title row has "New app" and Documentation; no sites shows the empty state of CLI-110. "New app" opens a form (name, port); Create reserves the name (SITE-24), then shows `dalan http <port> --name <name>` with Copy. Setup steps SHALL be only in the site guide (CLI-38). A non-builder sees how to become one.

#### Scenario: Reserve
- **WHEN** a builder presses "New app", gives the name `mysite` and port `3000`, and presses Create
- **THEN** the name appears in the list, a toast says so, and the form shows `dalan http 3000 --name mysite`; a taken name shows its error

#### Scenario: Only the headers
- **GIVEN** a builder with the apps `shop` and `blog`
- **WHEN** they open "My apps"
- **THEN** each row shows only the name, the address and online or offline, with no Delete and no login switch, and a tap on `shop` opens `/dashboard/apps/shop`

#### Scenario: Guide commands
- **WHEN** a builder opens "My apps"
- **THEN** there is no install line, login command or `dalan service install` on the page

#### Scenario: Not a builder
- **WHEN** a user who is not a builder opens "My apps"
- **THEN** they see the way to become a builder, and no site list

## ADDED Requirements

### Requirement: CLI-140 An app's own page
`/dashboard/apps/<name>` SHALL be the page of the builder's app `<name>`, with Back to My apps and three cards: the app (address link, online or offline refreshed every 10 seconds, `dalan http 3000 --name <name>` with Copy), Login with Dalan for this app only (CLI-97, CLI-139), and Delete. A name that is not the builder's app SHALL say so, with a way back. A non-builder sees My apps (CLI-23).

#### Scenario: Open an app
- **GIVEN** the builder's app `shop` is online
- **WHEN** they open `/dashboard/apps/shop`
- **THEN** the page shows `shop`, its address, "Online", the start command with Copy, and the Login with Dalan switches of `shop` only

#### Scenario: Delete
- **WHEN** the builder presses Delete on `shop` and confirms
- **THEN** the site is deleted, a toast says so, and My apps opens without `shop`

#### Scenario: Not an app of theirs
- **WHEN** a builder opens `/dashboard/apps/other`
- **THEN** the page says the app is not in their apps, with a button back to My apps
