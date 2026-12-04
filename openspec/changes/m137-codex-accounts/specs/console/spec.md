## ADDED Requirements

### Requirement: CON-54 Codex accounts
The console SHALL know Codex accounts: "This PC" (`pc`, the PC's own `codex login`) and named accounts. A named
account SHALL have its own 0700 folder inside the console's folder, used as `CODEX_HOME` when Codex runs on it, and
holding its own sign-in (`auth.json`, 0600, written by Codex itself, because Codex refreshes it). Every other entry of
the PC's Codex folder (sessions, history, settings) SHALL be linked into it, so a Codex thread goes on on any account.
A Codex run on `pc` SHALL get no `CODEX_HOME` from the console. No Codex process SHALL get a Claude token.

#### Scenario: A run on a named account
- **GIVEN** the Codex account `work`
- **WHEN** a chat on `work` sends a Codex message
- **THEN** Codex runs with `CODEX_HOME` set to `work`'s folder, whose `sessions` is a link to the PC's Codex sessions

#### Scenario: A run on this PC
- **GIVEN** a chat on the Codex account `pc`
- **WHEN** it sends a Codex message
- **THEN** Codex runs without a `CODEX_HOME` set by the console

### Requirement: CON-55 Add a Codex account
⚙︎ Settings → Codex accounts SHALL add an account with its name (the id), a display name, a note and one of two ways:
sign in with ChatGPT (`codex login --device-auth` in the account's folder: the page shows the sign-in address as a
button and the one-time code with a copy button, and says when the sign-in is done or failed) or an API key
(`codex login --with-api-key`, the key from stdin). The account SHALL be saved only after the sign-in worked; a failed or
expired one leaves nothing. `dalan console codex-accounts add NAME [--api-key] [--label T] [--note T]` does the same
on the PC (the key from stdin). Every add is in the audit log, never the key.

#### Scenario: Sign in with ChatGPT
- **GIVEN** the add form with the name `work` and "Sign in with ChatGPT"
- **WHEN** the owner adds it
- **THEN** the page shows the address and the code, and when the sign-in ends well, `work` is in the list

#### Scenario: API key
- **GIVEN** the add form with the name `team` and an API key
- **WHEN** the owner adds it
- **THEN** `team` is in the list, and the key reached Codex only on stdin

#### Scenario: A failed sign-in
- **GIVEN** a sign-in that Codex ends with an error
- **WHEN** it ends
- **THEN** the page says it failed and no account is added

### Requirement: CON-56 The default Codex account and one chat's account
⚙︎ Settings SHALL set the default Codex account, which new Codex chats use. A chat on Codex SHALL show its Codex
account beside its state, as a button that lists the Codex accounts; a pick SHALL switch only that chat, from its next
message, and SHALL also become the default Codex account. A chat SHALL reopen on the Codex account it last ran on.

#### Scenario: Default
- **GIVEN** the Codex accounts `pc` and `work`
- **WHEN** ⚙︎ Settings makes `work` the default Codex account
- **THEN** a new Codex chat runs on `work`

#### Scenario: One chat
- **GIVEN** a Codex chat on `pc`
- **WHEN** the page switches it to `work`
- **THEN** its next message runs on `work`, and `work` is the default Codex account

### Requirement: CON-57 Edit and remove a Codex account
Every Codex account but "This PC" SHALL have an edit button for its display name and note, and a remove button that
asks first. Removing SHALL delete only the account's own folder (its sign-in and the links), never the PC's Codex
files the links point to; chats on it go on on `pc`. The CLI has `codex-accounts edit NAME [--label T] [--note T]`,
`remove NAME` and `default NAME`. Every change is in the audit log.

#### Scenario: Remove keeps the PC's files
- **GIVEN** the Codex account `work`
- **WHEN** the owner removes it
- **THEN** its folder is gone, and the PC's Codex sessions are still there
