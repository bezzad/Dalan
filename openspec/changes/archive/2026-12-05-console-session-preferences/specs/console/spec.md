## MODIFIED Requirements

### Requirement: CON-32 One session, one account
Each chat SHALL run on its own Claude account, shown beside its state as a button that lists the accounts. Picking
another SHALL switch only that session: it resumes on the new account (CON-27), after the current answer when one
runs. ⚙︎ Settings' default account SHALL be used only by new sessions. A session SHALL reopen on the account it last
ran on.

#### Scenario: Only this session
- **GIVEN** two open chats on the account `pc`
- **WHEN** the page switches the first one to `work`
- **THEN** the first resumes its session with `work`'s token, the second still runs on `pc`, and the configured default remains unchanged

#### Scenario: Default account
- **GIVEN** an open chat on `pc`
- **WHEN** ⚙︎ Settings makes `work` the default account
- **THEN** the open chat stays on `pc`, and a new session starts on `work`

#### Scenario: Reopen
- **GIVEN** a session switched to `work` and closed
- **WHEN** the page reopens it
- **THEN** it runs on `work`

### Requirement: CON-64 The default Codex account and one chat's account
⚙︎ Settings SHALL set the default Codex account, which new Codex chats use. A chat on Codex SHALL show its Codex
account beside its state, as a button that lists the Codex accounts; a pick SHALL switch only that chat, from its next
message. A chat selection SHALL leave the default Codex account unchanged. A chat SHALL reopen on the Codex account it last ran on.

#### Scenario: Default
- **GIVEN** the Codex accounts `pc` and `work`
- **WHEN** ⚙︎ Settings makes `work` the default Codex account
- **THEN** a new Codex chat runs on `work`

#### Scenario: One chat
- **GIVEN** a Codex chat on `pc`
- **WHEN** the page switches it to `work`
- **THEN** its next message runs on `work`, and the configured default remains unchanged

## ADDED Requirements

### Requirement: CON-70 Claude model for this session
A Claude session or its draft SHALL offer a model from the agent catalog beside the account control. Its selection SHALL leave other sessions and defaults unchanged. An existing idle Claude session SHALL resume the same conversation on the selected model, including after reopening. While Claude is answering, the picker SHALL explain when a change is available.

#### Scenario: Switch and reopen
- **GIVEN** an idle Claude session and a separate chat
- **WHEN** the owner chooses a model in the first session
- **THEN** the next message uses that model in the same conversation, the model is restored on reopen, and the other chat and default are unaffected
