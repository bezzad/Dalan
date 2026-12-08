## MODIFIED Requirements

### Requirement: CON-92 The console watches a session's pull requests
The console SHALL watch every GitHub pull request link (`https://github.com/OWNER/REPO/pull/N`) in a session's AI text
or tool result, at most `pr_watch_max` per session, with `gh pr view` every `pr_watch_interval` seconds, also with no
page open, for `pr_watch_hours` at most. A link `gh` cannot find at its first check SHALL be dropped. The list SHALL be kept in the store. A state SHALL be `pending`, `success`,
`failure`, `open` (no checks), `merged` or `closed`. `pr_watch` off SHALL stop it.

#### Scenario: A new pull request
- **GIVEN** a chat whose Claude prints `https://github.com/o/r/pull/7`
- **WHEN** `gh` says its checks still run
- **THEN** the chat gets a `prs` event with pull request 7 in state `pending`
- **AND** `/api/sessions` lists it under that session

#### Scenario: An old link
- **WHEN** Claude prints the link of a pull request that is already merged or closed
- **THEN** it is dropped at the first check and the session gets no message about it

#### Scenario: A failed check
- **WHEN** a check ends failed, cancelled or timed out
- **THEN** the state is `failure` and the check's name is in its failed list

#### Scenario: A link to no pull request
- **WHEN** Claude prints `https://github.com/o/r/pull/99` and `gh` answers that it cannot resolve it
- **THEN** it is dropped at the first check and shows no badge
- **AND** a pull request `gh` cannot read for another reason (no network) stays and is checked again
