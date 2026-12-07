## ADDED Requirements

### Requirement: CON-95 A switch shows only what the console confirmed
A pick of another account for a chat SHALL be shown as done only when the console's state confirms it. Until then the
account button SHALL show a moving skeleton with the picked account and be marked busy. The console SHALL answer every
pick at once with the chat's state: the new account, or the account in use and `next_account` while the switch waits
for the end of the current answer. With no answer within `switch_wait` seconds the page SHALL say so, reconnect and send
the pick again once; with still no answer it SHALL show an error and the account in use. The console SHALL NOT switch a
session's account by itself: only a person's pick does.

#### Scenario: Confirmed
- **GIVEN** an idle chat on `pc`
- **WHEN** the owner picks `work` on the chat's account button
- **THEN** the button shows a moving skeleton with `work` until the state says `work`, then "This session goes on with work"

#### Scenario: While Claude answers
- **GIVEN** a chat on `pc` while Claude answers
- **WHEN** the owner picks `work`
- **THEN** the console answers at once with the account `pc` and `next_account` `work`, and the page says it goes on with `work` after this answer

#### Scenario: Lost
- **GIVEN** a chat whose stream is dead though the page thinks it is open
- **WHEN** the owner picks `work` and nothing answers within `switch_wait` seconds
- **THEN** the page says the console did not answer, reconnects and sends the pick again
- **AND** when that is not answered either, it shows an error and the button shows `pc` again, never "switched"
