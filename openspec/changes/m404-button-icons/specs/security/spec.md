## ADDED Requirements

### Requirement: SEC-17 An uploaded icon is never served or drawn as it came
The server SHALL check an icon by its content and SHALL give users only a PNG that the converter drew. For an SVG it SHALL write a new file from an allow list of shapes, gradients, clips, masks and local `#id` links, and draw only that. A script, `on` attribute, `foreignObject`, text, picture, filter, animation, CSS `@` rule or outside address SHALL be 400 `unsafe_icon`. No DTD, entity or outside file SHALL be read. The uploaded file SHALL NOT be kept or logged.

#### Scenario: Active content
- **WHEN** the owner sends SVGs with `<script>`, `onload`, `<foreignObject>`, `<animate>`, and a `javascript:` link
- **THEN** each answer is 400 `unsafe_icon` whose message names the part, and the converter was not called

#### Scenario: Outside addresses
- **WHEN** an SVG names `http://127.0.0.1/x`, `file:///etc/passwd`, `//host/x` or a `data:` address in `href`, `xlink:href`, a `url()` or an `@import`
- **THEN** each answer is 400 `unsafe_icon` and no file or address was opened

#### Scenario: Entities
- **WHEN** an SVG has a DOCTYPE with nested entities or an entity that names a file, and uses it
- **THEN** the answer is 400 `bad_icon` in under a second; an SVG with only a plain DOCTYPE is 201

#### Scenario: Files of common tools
- **WHEN** the owner sends icons exported from Inkscape, Illustrator and Figma with only shapes
- **THEN** each is 201 and the drawn picture is like the original

#### Scenario: Wrong content
- **WHEN** the file is HTML, a JPEG, a compressed `.svgz`, a broken PNG, or a PNG with 20000 pixels on a side
- **THEN** each answer is 400 `bad_icon`, whatever its name or `Content-Type` says

#### Scenario: Only a PNG comes out
- **GIVEN** a PNG icon with a text chunk and with HTML after its last chunk
- **WHEN** its address is read
- **THEN** the answer is `image/png` with `nosniff` and a `sandbox` policy, and has neither the text nor the HTML

### Requirement: SEC-18 The converter is alone in a locked room
The drawing program SHALL run outside the Dalan process: one process for each file, started by systemd, as a user of its own with no network, no rights, no writable disk and no view of `/etc/dalan`, `/var/lib/dalan`, `/var/backups/dalan` or home folders. Its command SHALL be fixed, with nothing from a user in it. It SHALL end after 5 seconds, 4 seconds of CPU or 256 MB. Only the `dalan` group SHALL reach its socket.

#### Scenario: What the unit says
- **WHEN** the tests read `dalan-icon.socket` and `dalan-icon@.service`
- **THEN** every limit and lock above is there, and the command is exactly `/usr/bin/rsvg-convert --format=png`

#### Scenario: Straight to the converter
- **GIVEN** the units run on a CI machine
- **WHEN** an SVG that names `/etc/passwd` and an `http` address is sent straight to the socket
- **THEN** the picture shows neither and no connection was made

#### Scenario: It hangs or eats memory
- **WHEN** a file keeps the converter busy or needs more than 256 MB
- **THEN** the process is stopped within 6 seconds, the upload answers 400 `icon_not_drawn`, and Dalan and the next upload work

### Requirement: SEC-19 Uploads of icons cannot use up the server
A user SHALL send at most `Relay:ButtonIconUploadsPerHour` (start 200) icon files an hour, else 429 `rate_limited` with `Retry-After`. At most `Relay:ButtonIconConversions` (start 2) SHALL be drawn at once. A file SHALL wait at most `Relay:ButtonIconConvertSeconds` (start 8) for its place, else 503 `icon_converter_unavailable`, and the same time for its picture. The server SHALL stop reading a file or a picture at its size limit. With no converter: 503, and everything else works.

#### Scenario: Too many
- **GIVEN** `Relay:ButtonIconUploadsPerHour` is 2
- **WHEN** a user sends three files, the second one bad
- **THEN** the third answer is 429 with `Retry-After`

#### Scenario: Many at once
- **WHEN** 10 files of different users arrive together
- **THEN** never more than 2 are drawn at the same time, and each one answers 201 or 503

#### Scenario: No converter
- **GIVEN** no socket at `Relay:IconConverterSocket`
- **WHEN** the owner adds an icon, and a bot sends a message with an icon
- **THEN** the first is 503 `icon_converter_unavailable` and nothing is stored, and the second works

#### Scenario: A wrong picture
- **WHEN** the converter gives nothing, a text, a PNG of another size, or never stops writing
- **THEN** the answer is 400 `icon_not_drawn` and the old picture stays
