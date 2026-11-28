## MODIFIED Requirements

### Requirement: AUTH-32 The account with products is kept
Products SHALL be bots not deleted, sites, demos and access keys. An admin's account (SEC-14) SHALL always be kept; else, when only one account has products, that account; else (products on both sides or on neither) the current session's. Products SHALL NOT stop a merge: they move to the kept account (AUTH-46).

#### Scenario: The other account has bots
- **GIVEN** Sara's phone account has no products and her email account has a bot
- **WHEN** she merges them
- **THEN** the email account is kept with its bot and gets the phone

#### Scenario: Admin
- **GIVEN** the admin's phone account and an email account of the same person with no products
- **WHEN** the merge is done with the admin's TOTP code (SEC-15)
- **THEN** the admin's account is kept and gets the email; the email account is deleted

#### Scenario: Neither has products
- **WHEN** two accounts with no products are merged
- **THEN** the account of the current session is kept

#### Scenario: Both have products
- **GIVEN** each account has a bot
- **WHEN** the user posts `/api/account/merge`
- **THEN** the answer is 200, the current session's account is kept, and it owns both bots

### Requirement: AUTH-34 After the merge
After a merge the other account SHALL be deleted with its sessions, and the person SHALL be logged in as the kept account (a new session when the kept account is not the current one). The audit log SHALL get `user {from} merged into user {into}` with the way. Rows of the access log (ADM-01) SHALL NOT be changed. A `UserMerged` event SHALL go to the other services (REL-55, AUTH-46). The other account's OAuth codes and tokens SHALL end.

#### Scenario: Logged in as the kept account
- **GIVEN** the current account is merged into the phone account that has bots
- **WHEN** the merge is done
- **THEN** the answer is 200 with new session cookies of the phone account, and the old account and its sessions are gone

#### Scenario: Logs
- **WHEN** user 9 is merged into user 4
- **THEN** the audit log has `user 9 merged into user 4`, and the access log rows of user 9 are unchanged

## ADDED Requirements

### Requirement: AUTH-46 Everything moves to the kept account
A merge SHALL move every owned row of the other account to the kept one: bots with their tokens, sites, demos, access keys, OAuth apps and consents, chats, files and notices. Identity SHALL move its rows in the merge transaction; each other service in one transaction of its own on `UserMerged`, called again until done. No token SHALL name a user. The other account's id SHALL never be given again; `identity.merges` keeps where it went.

#### Scenario: Both have products
- **GIVEN** the current account has a bot, and the other account has a bot, a site, an access key and an OAuth app
- **WHEN** the merge is done
- **THEN** the current account owns both bots, the site, the key and the app, and the other bot's old token still works

#### Scenario: An admin is kept
- **GIVEN** the admin's account and another account of the same person with a bot
- **WHEN** the merge is done with the admin's code (SEC-15)
- **THEN** the admin's account is kept and owns the bot

#### Scenario: The old id is closed
- **GIVEN** user 9 was merged into user 4
- **WHEN** a new account is made
- **THEN** its id is larger than 9, and `identity.merges` has 9 into 4
