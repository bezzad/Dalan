## ADDED Requirements

### Requirement: CLI-222 One loaded speech engine
The client SHALL keep one loaded speech engine per page, shared by dictation and file transcription. Changing the chat or hiding the page SHALL stop the microphone and cancel the running work as before, and SHALL NOT unload the engine. Only the engine SHALL be reused: no audio, text or session SHALL pass to another chat. Logout or a known ended session SHALL end the engine. After no speech use for the admin's idle time (default 10 minutes) the client SHALL free it, and the next use SHALL load it again.

#### Scenario: Other chat and hidden tab
- **GIVEN** dictation has run in one chat
- **WHEN** the person opens another chat, hides the tab, shows it again and dictates
- **THEN** the engine was loaded once, the microphone stopped at each leave and no earlier words appear

#### Scenario: Idle
- **WHEN** no speech is used for the idle time
- **THEN** the engine is freed and the next dictation loads it again

#### Scenario: Logout
- **WHEN** the person logs out
- **THEN** the engine ends
