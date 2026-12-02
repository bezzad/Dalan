## ADDED Requirements

### Requirement: CLI-156 A site's requests on its own page
The live traffic table of the site guide (CLI-111, SITE-27) SHALL show only the newest 10 requests, newest on top, and, once the guide follows one of the builder's sites, an "All requests" button (not a text link) that opens that app's page. The app's page (CLI-140) SHALL have a "Requests" card with the same table a page of 20 at a time (SITE-45), with "Newer" and "Older" buttons; only the newest page is live. A request SHALL show once, however often the table asks again.

#### Scenario: The guide shows 10
- **GIVEN** the builder's site `mysite` has 25 kept requests, the newest `/hello`
- **WHEN** they choose `mysite` in the site guide
- **THEN** step 5 shows 10 rows, `/hello` on top, and an "All requests" button

#### Scenario: All on the app's page
- **WHEN** they press "All requests"
- **THEN** `/dashboard/apps/mysite` opens and its Requests card shows the newest 20, each once, `/hello` on top
- **WHEN** they press "Older", then "Newer"
- **THEN** the card shows the oldest 5, then the newest 20 again

## MODIFIED Requirements

### Requirement: CLI-140 An app's own page
`/dashboard/apps/<name>` SHALL be the page of the builder's app `<name>`, with Back to My apps and five cards: the app (address link, online or offline refreshed every 10 seconds, `dalan http 3000 --name <name>` with Copy), its requests (CLI-156), "Run it" (CLI-150), Login with Dalan for this app only (CLI-97, CLI-139), and Delete. A name that is not the builder's app SHALL say so, with a way back. A non-builder sees My apps (CLI-23).

#### Scenario: Open an app
- **GIVEN** the builder's app `shop` is online
- **WHEN** they open `/dashboard/apps/shop`
- **THEN** the page shows `shop`, its address, "Online", the start command with Copy, its requests, "Run it", and the Login with Dalan switches of `shop` only

#### Scenario: Delete
- **WHEN** the builder presses Delete on `shop` and confirms
- **THEN** the site is deleted, a toast says so, and My apps opens without `shop`

#### Scenario: Not an app of theirs
- **WHEN** a builder opens `/dashboard/apps/other`
- **THEN** the page says the app is not in their apps, with a button back to My apps
