## ADDED Requirements

### Requirement: CON-97 A session keeps its own engine
The console SHALL remember the engine each session last ran on and SHALL reopen the session on it, whatever engine the
page sends; a session never switched SHALL run on Claude, and a model or effort of the other engine SHALL go back to the
default. The session list SHALL say each session's engine. An engine picked in an open chat SHALL change only that chat,
never the default of new sessions. A Codex chat's account menu SHALL list the Claude accounts under "Back to Claude"; a
tap SHALL bring the chat back to Claude on that account.

#### Scenario: Another session after a Codex chat
- **GIVEN** a session switched to Codex, and another one never switched
- **WHEN** the page opens the other one while it still shows Codex
- **THEN** it opens on Claude with the default model and effort
- **AND** the first one reopens on Codex until it is switched back

#### Scenario: Back to Claude from the account menu
- **GIVEN** an idle Codex chat and a Claude account `work`
- **WHEN** the owner opens the chat's account menu and taps `work` under "Back to Claude"
- **THEN** the chat goes on with Claude on `work`, and new sessions still start on the app's default
