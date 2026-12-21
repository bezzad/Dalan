## ADDED Requirements

### Requirement: CON-380 The console keeps its own copy of every file of a chat
Every file uploaded from the page and every file an agent attaches SHALL be copied into the console's file store
(`console-files`, outside the console's own folder), under an id, with its name, type (from its first bytes), size, time,
direction (received from the owner, or sent by the agent) and the chats it belongs to. The copy SHALL not depend on the
original: deleting the original, a worktree, a thread, a model switch or a restart SHALL not remove it. A chat SHALL list
its files (`GET /api/files?sid=`), newest first. `files_total_mb` (5000) SHALL cap the store, the oldest going first,
and `files_keep_days` (0 = forever) SHALL remove files older than that; a message whose file is gone shows it as gone.

#### Scenario: Original deleted
- **GIVEN** an agent attached `report.pdf` from a worktree
- **WHEN** the worktree and the original are deleted and the console restarts
- **THEN** the chat still lists `report.pdf` and it still downloads

#### Scenario: Cap
- **WHEN** the store passes `files_total_mb`
- **THEN** the oldest files go first and the newest stays

### Requirement: CON-381 An agent gives a file with the attachment line
A line `[[console:attachment]] {"path": "/absolute/path/report.pdf", "name": "report.pdf"}` in an answer of Claude or Codex, in a
chat, a thread or a main session, SHALL be taken out of the shown text and its file attached under that answer; several
lines attach several files (at most `attach_max`, 10 per answer). The console SHALL tell the agent the result of each
file in its next message (done with the id, or refused with the reason); an agent SHALL say a file was given only after that
confirmation. A file a thread attaches SHALL also show in the chat of its main session, with the thread's name, and
in that chat's file list. The rule SHALL be in the prompt of every engine, thread and main session: a file, image, report,
document or archive the owner asks for is given with this line, never only a local path. The history SHALL show the
files again, with no raw line.

#### Scenario: Two files
- **WHEN** an answer has two attachment lines for `report.pdf` and `chart.png`
- **THEN** the chat shows the text with a PDF preview and an image, no raw line, and the agent is told both were registered

#### Scenario: Refused
- **WHEN** a line names `/home/u/.ssh/id_rsa`
- **THEN** nothing is attached and the agent is told "not allowed" with the reason

#### Scenario: A thread's file
- **WHEN** a thread attaches `out.zip`
- **THEN** its main chat shows the file under the thread's name

### Requirement: CON-382 What an agent may attach
The path SHALL be resolved (symlinks followed) and SHALL be a regular, non-empty file of at most `attach_mb` (50) MB inside
the session's project folders, its own working folder, the console's file store, or a folder in `attach_dirs`. The
console's own folder, the agents' own folders (`~/.claude`, `~/.codex`), `.ssh`, `.gnupg`, `.aws`, `.kube`, `.config/dalan`, and files
named like secrets (`.env*`, `auth.json`, `credentials*`, `id_rsa*`, `id_ed25519*`, `*.pem`, `*.key`, `.netrc`, `.npmrc`,
`.pypirc`, `*.kdbx`) SHALL never be attached, in any folder. A type its name claims (png, jpg, gif, webp, pdf, zip, docx, xlsx,
pptx, or text) SHALL match its first bytes. The path SHALL never reach the page: it shows the name.

#### Scenario: Symlink escape
- **GIVEN** `out/link.txt` in the project is a symlink to `/etc/passwd`
- **WHEN** an agent attaches it
- **THEN** it is refused as outside the allowed folders

#### Scenario: Name lies
- **WHEN** `x.png` holds a ZIP
- **THEN** it is refused: the content does not match its type

### Requirement: CON-383 Uploads of many files for both engines
The message box SHALL take several files (📎, drop, paste, the phone's camera), at most `upload_max_files` (10) per
message, of any type but `upload_deny_ext` (programs and installers by default), up to `upload_mb`. Each goes into the file
store, checked as CON-382's type rule, and sits in the box as a preview with a remove button until sent. The agent SHALL
get each file's path in the message (`Attached file: <path>`), a photo also as an image block for Claude, so Claude and Codex both
can read, analyse and, when asked, edit it; the file's folder is readable by them. A file of the message SHALL belong to its chat.

#### Scenario: A PDF and a photo
- **WHEN** the owner sends a PDF and a photo with a question
- **THEN** both are in the chat's files, the user's bubble shows both, and the agent has both paths

#### Scenario: Too many or denied
- **WHEN** an 11th file is added, or `setup.exe`
- **THEN** it is refused with a short reason

### Requirement: CON-384 Downloads are safe
`GET /api/file?id=` SHALL need the console login and a chat the owner may open; an unknown or removed file SHALL be 404. It
SHALL send `X-Content-Type-Options: nosniff` and the name as `Content-Disposition`. Only a PNG, JPEG, GIF, WebP or PDF (by its
first bytes) MAY be shown inline (`inline=1`), with its real type; any other file, SVG and HTML included, SHALL be an attachment as
`application/octet-stream` with `Content-Security-Policy: sandbox`. No answer SHALL hold the real path. No file SHALL go to another host (Rule 7).

#### Scenario: HTML never runs
- **WHEN** a file `page.html` is opened with `inline=1`
- **THEN** it comes as a download, not as a page

#### Scenario: No login
- **WHEN** the link is opened with no console login
- **THEN** it is refused

### Requirement: CON-385 The chat shows a file
An image SHALL show in the chat and open large (full screen, zoom, Download, Share). A PDF SHALL show a preview with
Open (full screen), Download and Share. Any other file SHALL be a card: an icon of its kind, the name, kind, size, and Download
(and Share where the device has the Web Share API). It SHALL use the design system (the button variants, tokens, logical
properties), work on a phone and a desktop, in Persian and English, light and dark.

#### Scenario: Phone
- **WHEN** a 390px phone opens a chat with a PDF and a PNG
- **THEN** both show with no sideways scroll, and Download is a 32px button

### Requirement: CON-386 A chat's files
The chat options SHALL have **Files**: a list of the files of this chat, received and sent, each with its icon, name, size, time, a
received or sent badge, and Open and Download; with an empty state.

#### Scenario: Open the list
- **WHEN** the owner opens Files in a chat that got one upload and one attachment
- **THEN** both are listed, newest first, each with its direction
