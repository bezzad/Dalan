## ADDED Requirements

### Requirement: CON-474 The end of the sign-in leads to the login
When the sign-in is over the console's page SHALL go to the passkey page of its own address by itself, once, and come back to the same view after it, whatever it was doing. Only the gate's redirect to that page SHALL count as the end; no answer, a 5xx, an offline computer or a refusal by the console itself SHALL never lead there. The way back SHALL be a path of the same address. A hidden page SHALL wait until it is seen.

#### Scenario: An open chat
- **GIVEN** an open chat on a phone, with nobody pressing anything
- **WHEN** the passkey session ends
- **THEN** the page goes to `/.dalan/passkey`, and after the passkey the same chat is open

#### Scenario: Back from the background
- **WHEN** the session ended while the app was in the background, and the owner opens it again
- **THEN** it goes to the passkey page at once

#### Scenario: A Settings page
- **WHEN** the session ends while Settings, General is open
- **THEN** after the passkey Settings, General is open

#### Scenario: A slow line
- **WHEN** the passkey page needs longer to come than the page's own checks are apart
- **THEN** no check cancels it

#### Scenario: No connection
- **WHEN** the network is gone, or every call gets 502
- **THEN** the page stays, and goes on when the connection is back

#### Scenario: The owner cancels the passkey
- **WHEN** the passkey is cancelled
- **THEN** the passkey page stays, with no loop

### Requirement: CON-475 The box survives the login
When the page goes to the login (CON-474) it SHALL keep the open chat, the typed text, the reply line, the files and a message that is on its way or held (CON-465), and give them back after it. A message on its way SHALL be taken once: it goes again with the same id, and not when the chat already shows it. What was kept SHALL be removed as the page comes back and by Sign out.

#### Scenario: Typed text
- **WHEN** the session ends while a text is in the box
- **THEN** after the passkey the text is in the box of the same chat, and nothing was sent

#### Scenario: A message at that moment
- **WHEN** the owner sends a message or a command and the gate refuses it
- **THEN** after the passkey the console gets it once, and the box is empty

#### Scenario: The console already had it
- **GIVEN** a message the console took, whose ack never came
- **WHEN** the session ends and the owner logs in
- **THEN** the message is not sent again, and the box is empty

#### Scenario: Files
- **WHEN** the session ends with a photo in the box, up or still going up
- **THEN** after the passkey the photo is in the box, goes up if it was not up, and goes with the message

### Requirement: CON-476 The console's own cookie never asks for a passkey
When only the console's own cookie is over (`cookie_ttl`), the page SHALL renew it and go on without loading again. On `localhost`, with no Dalan in front (CON-471), the page SHALL load itself again and never go to a passkey page.

#### Scenario: Only the console's cookie is over
- **GIVEN** a passkey session that is still good
- **WHEN** the owner sends a message and the console answers 401
- **THEN** the page is not loaded again, and the message is taken once

#### Scenario: With no Dalan
- **GIVEN** a console opened with `console open`
- **WHEN** its cookie is over
- **THEN** the page loads again and shows how to log in

## MODIFIED Requirements

### Requirement: CON-466 An expired sign-in keeps the files in the box
While files are in the message box, the page SHALL NOT reload by itself for a new build, and an expired sign-in SHALL NOT lose them: they go along to the login and back (CON-475). In a browser that cannot keep them the page SHALL stay, say that the owner must sign in, with a button that opens the sign-in in a new tab, and go on by itself after it, with the new csrf token.

#### Scenario: Signed out during an upload
- **GIVEN** a photo that is going up, in a browser with no storage for files
- **WHEN** the passkey session ends
- **THEN** the page is not reloaded, the tile stays, and the line says "Sign in again to go on" with a button
- **AND** after the owner signed in and came back, the photo goes up

#### Scenario: A new csrf token
- **WHEN** an upload is answered 403 because the token has changed
- **THEN** the page reads the new token and sends the piece again
