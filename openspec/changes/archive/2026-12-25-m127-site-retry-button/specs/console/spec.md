## MODIFIED Requirements

### Requirement: CON-41 Every account is listed, and a missing one is explained
The AI accounts card SHALL list every account of the console's store (`/api/state` `accounts`), the same ones `dalan console accounts list` prints for the same folder. When only "This PC" exists, the card SHALL say which folder the page reads, so a command that wrote to another folder is easy to see. The card SHALL show no stray text such as "null" when there is no hint.

#### Scenario: Accounts added by the terminal
- **GIVEN** `dalan console accounts add work` ran on the console's folder
- **WHEN** the owner opens Settings
- **THEN** the card lists `work` beside This PC, and the chat bar offers the switch, and the card has no text "null"
