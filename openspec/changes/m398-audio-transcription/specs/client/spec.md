## ADDED Requirements

### Requirement: CLI-218 Transcribe an audio caption
When speech is enabled, the client SHALL offer transcription on picked, pasted and dropped audio and on a voice recording. Only a press SHALL start it. The editable caption SHALL show words during recognition, keep the user's typing and leave the original audio available for explicit Send.

#### Scenario: An audio attachment
- **WHEN** a person attaches audio by each route, requests transcription, edits the caption during recognition and sends
- **THEN** the caption shows partial words before completion, retains edits and accompanies the unchanged file only after Send

#### Scenario: A recording
- **WHEN** a person records a voice and chooses transcription
- **THEN** recording stops and the voice waits with its editable transcript until the person sends it as a voice or discards it

### Requirement: CLI-219 Read a voice or audio message
Each voice and audio player in a bot chat SHALL offer local transcription when speech is enabled. Only a press SHALL start it. The client SHALL display progressive text under the corresponding player without writing to the composer or sending anything.

#### Scenario: Read a message
- **WHEN** the person requests words on a voice or audio message
- **THEN** the player shows words before completion, keeps them across chat redraws and leaves the draft unchanged

### Requirement: CLI-220 Bounded local audio processing
The client SHALL use the browser to decode OGG, OPUS, MP3, WAV, M4A and WEBM where supported. It SHALL feed 16 kHz mono chunks with back-pressure to the same TinyASR instance as dictation. It SHALL disable competing starts while busy, respect admin size and duration limits, keep audio local and use no other engine. Cancel SHALL stop work, release file resources and ignore late results at any stage.

#### Scenario: Browser formats
- **WHEN** each format is selected
- **THEN** a supported file yields words and a file the browser cannot decode gives one short local error

#### Scenario: Long audio and cancellation
- **WHEN** a long file is processed or the person cancels during preparation or recognition
- **THEN** the page remains responsive, recognition waits for each chunk and cancellation permits another session without late edits

#### Scenario: One recogniser
- **WHEN** a person alternates dictation and file recognition
- **THEN** the actions exclude each other and reuse one loaded model

#### Scenario: Admin bounds
- **WHEN** the file exceeds the configured byte or time limit
- **THEN** transcription is refused and the original attachment remains available
