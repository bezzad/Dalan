## ADDED Requirements

### Requirement: CON-381 The console keeps its own copy of every file of a chat
The console SHALL keep a protected copy of every file in the chat, with its metadata, for download and history. An upload SHALL also have an editable working copy for the agent. Files SHALL survive restarts, engine changes and deletion of their source. The console SHALL remove the oldest files beyond `files_total_mb` (5000) and remove files older than `files_keep_days` (0 = forever).

#### Scenario: Original deleted
- **GIVEN** an agent attached `report.pdf` from a worktree
- **WHEN** the worktree and the original are deleted and the console restarts
- **THEN** the chat still lists `report.pdf` and it still downloads

#### Scenario: Cap
- **WHEN** the store passes `files_total_mb`
- **THEN** the oldest files go first and the newest stays

### Requirement: CON-382 An agent gives a file with the attachment line
A line `[[console:attachment]] {"path", "name"}` in an answer SHALL be taken out of the shown text and its file shown under the answer, at most `attach_max` per answer. The console SHALL tell the originating agent each result, including success in a thread, before reporting completion to the main session. Every engine's prompt SHALL say a file the owner asks for is given with this line, never only a path. A thread's file SHALL also show in its main chat.

#### Scenario: Two files
- **WHEN** an answer has two attachment lines for `report.pdf` and `chart.png`
- **THEN** the chat shows the text with a PDF preview and an image, no raw line, and the agent is told both were registered

#### Scenario: Refused
- **WHEN** a line names `/home/u/.ssh/id_rsa`
- **THEN** nothing is attached and the agent is told "not allowed" with the reason

#### Scenario: A thread's file
- **WHEN** a thread attaches `out.zip`
- **THEN** the thread receives confirmation and its main chat shows the file under the thread's name

#### Scenario: Original download stays unchanged
- **GIVEN** the owner uploaded a document and the engine received a working copy
- **WHEN** the engine edits its copy
- **THEN** the chat still downloads the original and the agent can attach the changed version

### Requirement: CON-383 What an agent may attach
The path SHALL resolve (symlinks followed) to a regular, non-empty file of at most `attach_mb` (50) MB inside the session's project folders, its own folder, the chat's working copies of uploaded files or `attach_dirs`. Secrets, the console's folder and the agents' own folders SHALL never be attached, in any folder. The type its name claims SHALL match its first bytes. The path SHALL never reach the page.

#### Scenario: Symlink escape
- **GIVEN** `out/link.txt` in the project is a symlink to `/etc/passwd`
- **WHEN** an agent attaches it
- **THEN** it is refused as outside the allowed folders

#### Scenario: Name lies
- **WHEN** `x.png` holds a ZIP
- **THEN** it is refused: the content does not match its type

### Requirement: CON-384 Uploads of many files for both engines
The box SHALL take several files (📎, drop, paste, camera), at most `upload_max_files` (10), any type but `upload_deny_ext`, up to `upload_mb`, each checked by its first bytes and shown with a remove button until sent. The agent SHALL get each file's path in the message (`Attached file: <path>`), so Claude and Codex can read, analyse and edit it. A sent file SHALL belong to its chat.

#### Scenario: A PDF and a photo
- **WHEN** the owner sends a PDF and a photo with a question
- **THEN** both are in the chat's files, the user's bubble shows both, and the agent has both paths

#### Scenario: Too many or denied
- **WHEN** an 11th file is added, or `setup.exe`
- **THEN** it is refused with a short reason

### Requirement: CON-385 Downloads are safe
`GET /api/file?id=` SHALL need the console login and a chat the owner may open, and send `nosniff` and a `Content-Disposition`. Only a PNG, JPEG, GIF, WebP or PDF (by first bytes) MAY be shown inline; anything else, SVG and HTML included, SHALL download as `application/octet-stream` with `Content-Security-Policy: sandbox`. Nothing SHALL go to another host (Rule 7).

#### Scenario: HTML never runs
- **WHEN** a file `page.html` is opened with `inline=1`
- **THEN** it comes as a download, not as a page

#### Scenario: No login
- **WHEN** the link is opened with no console login
- **THEN** it is refused

### Requirement: CON-386 The chat shows a file
An image SHALL show in the chat and open large (full screen, zoom, Download, Share). A PDF SHALL show a preview with
Open (full screen), Download and Share. Any other file SHALL be a card: an icon of its kind, the name, kind, size, and Download
(and Share where the device has the Web Share API). It SHALL use the design system (the button variants, tokens, logical
properties), work on a phone and a desktop, in Persian and English, light and dark.

#### Scenario: Phone
- **WHEN** a 390px phone opens a chat with a PDF and a PNG
- **THEN** both show with no sideways scroll, and Download is a 32px button

### Requirement: CON-387 A chat's files
The chat options SHALL have **Files**: a list of the files of this chat, received and sent, each with its icon, name, size, time, a
received or sent badge, and Open and Download; with an empty state.

#### Scenario: Open the list
- **WHEN** the owner opens Files in a chat that got one upload and one attachment
- **THEN** both are listed, newest first, each with its direction
