## ADDED Requirements

### Requirement: CON-360 A thread's own account switch continues its task
When the owner switches a thread's Claude account or Codex account from the thread's own chat, the console SHALL treat
it like "Switch account and continue" on its card (CON-327): the pick SHALL be kept as the thread's own, and the task a
usage limit paused, or the task that stopped by itself (a limit, a closed chat or a restart), SHALL be queued once to go on
in the same session, with its context. The switch itself SHALL send nothing (no compact, carry or "continue" message), so
the task never runs twice. A task the owner or the main session stopped, a question and a permission wait SHALL stay as
they are. The main session SHALL get one line that the thread moved and goes on.

#### Scenario: A limited Claude thread
- **GIVEN** the thread "Wall" limited on `rs1`
- **WHEN** the owner opens its chat and picks the account `rs2` there
- **THEN** "Wall" goes on once on `rs2` in the same session, the "account was switched" message is not sent, and the main chat stays on `rs1`

#### Scenario: A limited Codex thread
- **GIVEN** a Codex thread limited by the quota of `quota8`
- **WHEN** the owner picks the Codex account `quota9` in its chat
- **THEN** it goes on once on `quota9`

#### Scenario: The owner's stop is kept
- **GIVEN** a thread the owner stopped
- **WHEN** the owner picks another account in its chat
- **THEN** the thread stays stopped and nothing is sent
