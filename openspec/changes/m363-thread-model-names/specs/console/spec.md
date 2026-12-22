## ADDED Requirements
### Requirement: CON-442 A thread and a session name their exact model
A thread's card, its own page and a session's card SHALL name the model in its readable form (`Opus 5.6`, `GPT-6.2-sol`),
never "Default model". The name SHALL be the one the engine reported; else the model set for the thread; else, for a queued
task, the router's choice now, which SHALL follow the router, the models that are on and a setup command. A model set after
the last answer SHALL win over that answer's report. An alias (`sonnet`) SHALL take the full name Claude last reported for
it, kept with the console's model list; before any report only its family name shows. With no model the text SHALL be
"Model not chosen yet", and "Model not recorded" on an ended thread. The console SHALL never guess a name.

#### Scenario: Queued
- **GIVEN** no free place, and a queued task the router gives to `sonnet`
- **WHEN** the owner opens the threads
- **THEN** its card and its Task routing details name Sonnet

#### Scenario: The choice changes
- **WHEN** the main session sets that thread to `haiku`, or the chosen model is turned off
- **THEN** the card names Haiku, or the router's new choice, before the thread starts

#### Scenario: Nothing chosen
- **GIVEN** a queued task that no model that is on fits
- **THEN** its card says "Model not chosen yet" / «مدل هنوز انتخاب نشده»

#### Scenario: Ended
- **GIVEN** an ended thread whose last answer came from `claude-sonnet-5-6`
- **THEN** its card says `Sonnet 5.6`, also after a restart of the console
- **AND** an ended thread with no record of its model says "Model not recorded" / «مدل ثبت نشده»
