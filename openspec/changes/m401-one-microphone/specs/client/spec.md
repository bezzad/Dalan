## MODIFIED Requirements

### Requirement: CLI-116 The message bar lines up
In the chat's message bar, one line of text in the box and every button beside it (commands, attach, keyboard, dictation, send) SHALL have the same height (`--compose-row`, 44px), so the middle of each button is the middle of the box. When the box grows past one line, the buttons SHALL stay their size at its bottom.

#### Scenario: One line
- **WHEN** the chat opens on a phone or a computer, in Persian or English
- **THEN** the middle of the first and the last button is within 1px of the middle of the box

### Requirement: CLI-215 Dictate in a bot chat
The composer SHALL have a distinct, labelled dictation icon in both languages when enabled. Dictation SHALL show and refine words during speech, preserve typed edits, committed sentences, replies and drafts, scroll to the latest words and continue across pauses. Stop SHALL release capture and finalize the remaining words. Sending, leaving or hiding SHALL release capture and discard late results. Dictation SHALL never send a message. It SHALL be the only microphone control of the message bar; with dictation off there is none. Send SHALL stay in its place, also with an empty box, and an empty box SHALL send nothing.

#### Scenario: An editable draft
- **WHEN** a person dictates, types, pauses, continues and stops
- **THEN** the draft shows words before Stop, replaces partial words without repeats and keeps the edits

#### Scenario: End capture
- **WHEN** a person sends, leaves or hides the chat
- **THEN** the microphone stops and late results cannot change the box

#### Scenario: Voice remains separate
- **WHEN** a bot chat opens with an empty box, in Persian or English
- **THEN** the only microphone is the dictation button, there is no record button or record bar, Send is shown and pressing it sends nothing

### Requirement: CLI-218 Transcribe an audio caption
When speech is enabled, the client SHALL offer transcription on picked, pasted and dropped audio. Only a press SHALL start it. The editable caption SHALL show words during recognition, keep the user's typing and leave the original audio available for explicit Send.

#### Scenario: An audio attachment
- **WHEN** a person attaches audio by each route, requests transcription, edits the caption during recognition and sends
- **THEN** the caption shows partial words before completion, retains edits and accompanies the unchanged file only after Send

#### Scenario: A recording
- **WHEN** a person attaches an audio file recorded earlier and chooses transcription
- **THEN** the file waits with its editable transcript until the person sends it or cancels

## REMOVED Requirements

### Requirement: CLI-46 Record a voice
**Reason**: The chat has one microphone, dictation (CLI-215).
**Migration**: Attach, paste or drop an audio file (CLI-16, CLI-47).

### Requirement: CLI-80 Line microphone on the voice button
**Reason**: The voice button is gone (CLI-46).
**Migration**: Dictation has its own icon (CLI-215).
