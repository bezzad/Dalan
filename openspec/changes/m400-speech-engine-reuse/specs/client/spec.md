## ADDED Requirements

### Requirement: CLI-222 One loaded speech engine
The client SHALL keep one loaded speech engine per page for dictation and file transcription. A chat change or a hidden page SHALL stop the microphone and the running work, and SHALL NOT unload the engine. No audio, text or session SHALL pass to another chat. Logout or an ended session SHALL end the engine. After the admin's idle time without use (default 10 minutes) the client SHALL free it.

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
