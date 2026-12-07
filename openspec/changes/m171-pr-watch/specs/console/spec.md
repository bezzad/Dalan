## ADDED Requirements

### Requirement: CON-92 The console watches a session's pull requests
The console SHALL watch every GitHub pull request link (`https://github.com/OWNER/REPO/pull/N`) that a session's AI
text or a tool result holds, for that session, at most `pr_watch_max` per session (the oldest goes).
The agent on the PC SHALL read its state and checks with `gh pr view` every `pr_watch_interval` seconds, also when no
page is open, and keep the list in the store, so a restart keeps it. A pull request already merged or closed at its
first check SHALL be dropped at once and SHALL NOT be told. A pull request SHALL be watched for `pr_watch_hours` at
most. Its state SHALL be one of: `pending` (a check runs), `success` (every check passed), `failure` (a check failed,
cancelled or timed out), `open` (no checks), `merged`, `closed`. `pr_watch` off SHALL stop all watching.

#### Scenario: A new pull request
- **GIVEN** a chat whose Claude prints `https://github.com/o/r/pull/7`
- **WHEN** `gh` says its checks still run
- **THEN** the chat gets a `prs` event with pull request 7 in state `pending`
- **AND** `/api/sessions` lists it under that session

#### Scenario: An old link
- **WHEN** Claude prints the link of a pull request that is already merged
- **THEN** it is dropped at the first check and the session gets no message about it

### Requirement: CON-93 A badge per pull request
The chat bar (after the title) and the session's card SHALL show one small badge per watched pull request: `PR` and
its number, then a dot: amber and pulsing for `pending`, green for `success`, red for `failure`, violet for `merged`,
grey for `open` and `closed`. Its tooltip SHALL give the title, the state and the failed checks. In the chat bar the
badge SHALL be an `a.button` that opens the pull request in a new tab (CON-48). A merged or closed pull request SHALL
leave the list `pr_watch_keep` seconds after the console saw it. A session with a watched pull request that is not
merged or closed SHALL be listed under "Active" on the Sessions page.

#### Scenario: CI passes
- **GIVEN** a watched pull request 7 in state `pending`
- **WHEN** all its checks pass
- **THEN** its badge `PR7` gets a green dot

### Requirement: CON-94 The session is told when its pull request changes
The console SHALL send a session one message when its watched pull request's state becomes `success`, `failure`,
`merged` or `closed`, starting with `[Console PR watch]`, with the number, the repository, the title and (for
`failure`) the failed checks, and what to do: go on, fix and push, or go on after the merge. The same state SHALL be
told once; a state seen at the first check is not told (the AI just saw it). A busy session SHALL get it after its turn ends. A session with no open chat SHALL be opened again by the
console on its own account (`--resume`) and told, even when the page is closed or shows another session; a session
busy elsewhere on the PC SHALL be told at a later check. The message SHALL show in the chat as a console message.
Every Claude's system prompt SHALL say that the console watches pull request links and tells the session, so it need
not wait for CI.

#### Scenario: CI fails while nobody looks
- **GIVEN** a watched pull request of a session with no open chat
- **WHEN** its check `build` fails
- **THEN** the console starts Claude with `--resume` of that session
- **AND** sends it `[Console PR watch] PR #7 (o/r) … CI failed: build …`

#### Scenario: Merged
- **WHEN** the watched pull request is merged
- **THEN** the session is told once that it was merged
- **AND** its badge turns violet, and leaves the list after `pr_watch_keep` seconds
