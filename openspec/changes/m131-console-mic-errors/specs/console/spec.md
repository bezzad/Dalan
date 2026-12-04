## ADDED Requirements

### Requirement: CON-49 Each speech error says its own cause
Only `not-allowed` SHALL be explained as a refused permission (CON-46), and any refusal in an iPhone Home Screen app by the Home Screen explanation of CON-46. `service-not-allowed` and `language-not-supported` SHALL say that the device's speech service is not available for that language and how to switch the language. A recognition that ends within five seconds with no words and no error SHALL show a message that nothing was heard. Every error box SHALL show the error code and the language beside it. Starting dictation SHALL NOT focus the message box.

#### Scenario: Language not supported
- **WHEN** speech recognition reports `language-not-supported` for Persian
- **THEN** the box says the speech service is not available for Persian, not that permission was refused

#### Scenario: Nothing heard
- **WHEN** the recognition ends a second after it started with no result and no error
- **THEN** a message says nothing was heard
