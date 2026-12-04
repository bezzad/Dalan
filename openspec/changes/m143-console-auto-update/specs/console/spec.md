## ADDED Requirements

### Requirement: CON-67 Automatic update only when the console is idle
Under the agent's launcher, ⚙︎ Settings → Console SHALL have an **Automatic update** switch (`auto_update`, on by default), saved with the console's settings and audited. When it is on, the console SHALL run the CON-53 check every `auto_update_check` seconds, and the agent SHALL switch to a downloaded version (CON-53 or AGT-26) only when the console is idle: no chat is working or waits for an answer, no Claude session on the PC is busy, and nobody used the page, a terminal, or a Claude or Codex terminal printed anything for `auto_update_quiet` seconds. Until then the update SHALL wait, and the button SHALL say so; pressing it SHALL install at once. When the switch is off, nothing SHALL be checked or switched by itself.

#### Scenario: Claude is working
- **GIVEN** automatic update is on and a newer release is out
- **WHEN** a chat's Claude is answering, or a Claude session on the PC is busy
- **THEN** the console does not restart; it switches only after all of it has been idle for `auto_update_quiet` seconds

#### Scenario: The owner types
- **GIVEN** a downloaded update waits
- **WHEN** the owner typed in a terminal a minute ago
- **THEN** the agent keeps running the old version

#### Scenario: Switch off
- **WHEN** the owner turns Automatic update off
- **THEN** the console checks nothing by itself, and an update the server offers is not switched to until the owner presses Check for update

#### Scenario: Install now
- **GIVEN** a downloaded update waits for an idle console
- **WHEN** the owner presses the button
- **THEN** the agent switches at once, as in CON-53
