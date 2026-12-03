## ADDED Requirements

### Requirement: CON-38 A new version reaches the open page
The console's static files SHALL be sent with `Cache-Control: no-cache`, so a restart with a new build is seen on the next load. An open page SHALL check the build (every minute, when it comes to the front, when it is back online) and SHALL reload when it differs; when a typed draft stops that, it SHALL show a banner with a Reload button instead of staying silent.

#### Scenario: New build while a draft is typed
- **GIVEN** the page is open with text in the message box
- **WHEN** the server reports another build
- **THEN** a banner with a Reload button shows and the draft is kept

### Requirement: CON-39 Select mode
The Sessions page SHALL have a Select button that turns select mode on and off. A long press on a card SHALL turn it on and tick that card. In select mode every card SHALL show a checkbox of at least 40 px (its own tap target) and a tap on a card SHALL tick or untick it and SHALL NOT open the session. Select mode SHALL end with Cancel or when nothing is ticked and the Select button is pressed. This replaces the always-visible small checkbox of CON-36.

#### Scenario: Tap in select mode
- **GIVEN** select mode is on
- **WHEN** the owner taps a session card
- **THEN** the card is ticked and the session is not opened

#### Scenario: Long press
- **WHEN** the owner presses a card for more than half a second
- **THEN** select mode is on and that card is ticked

### Requirement: CON-40 Hard refresh
⚙︎ Settings SHALL have a Hard refresh button beside Restart. It SHALL remove the page's service worker and caches and load the page again from the console.

#### Scenario: Hard refresh
- **WHEN** the owner presses Hard refresh
- **THEN** the page loads again, with no service worker or cache of the old one left

### Requirement: CON-41 Every account is listed, and a missing one is explained
The AI accounts card SHALL list every account of the console's store (`/api/state` `accounts`), the same ones `dalan console accounts list` prints for the same folder. When only "This PC" exists, the card SHALL say which folder the page reads, so a command that wrote to another folder is easy to see.

#### Scenario: Accounts added by the terminal
- **GIVEN** `dalan console accounts add work` ran on the console's folder
- **WHEN** the owner opens Settings
- **THEN** the card lists `work` beside This PC, and the chat bar offers the switch
