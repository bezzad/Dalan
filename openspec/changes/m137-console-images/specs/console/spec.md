## ADDED Requirements

### Requirement: CON-54 A photo is shown, not a path
A photo sent from the page (📎, paste or drop) whose bytes are PNG, JPEG, GIF or WebP and whose size is at most `image_mb` (default 5) SHALL be kept only in the console's memory (never written to disk) for at most an hour, and SHALL go to Claude inside the user message as an image block, the way Claude Code sends a pasted image; no path SHALL be added to the text. Before sending, the message box SHALL show a thumbnail of each photo with a button that removes it. In the chat, the user bubble SHALL show its photos, both live and when the session is opened again from its transcript, and a tap on a photo SHALL open it large. A photo SHALL be served only to a signed-in page (GET `/api/image`), from the memory or from the session's own transcript. For Codex the photos SHALL be passed as temporary files (`-i`) readable only by the user, deleted when the turn ends. Any other file, or a bigger photo, SHALL be saved and sent as a path as before.

#### Scenario: Paste a screenshot
- **WHEN** the owner pastes a screenshot into the message box
- **THEN** a thumbnail of that screenshot shows in the box, and nothing new is written to the uploads folder

#### Scenario: Send it
- **WHEN** the owner sends the message with the photo
- **THEN** Claude gets the text and an image block with the photo, the text has no path, and the bubble shows the photo

#### Scenario: Open the session again
- **WHEN** the session is opened again later
- **THEN** the bubble shows the photo, read from the transcript

#### Scenario: A PDF
- **WHEN** the owner attaches a PDF
- **THEN** it is saved to the uploads folder and its path goes in the text, as before
