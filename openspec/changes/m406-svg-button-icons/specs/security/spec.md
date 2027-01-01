## MODIFIED Requirements

### Requirement: SEC-04 The page loads only from its own origin
Every response SHALL carry `Content-Security-Policy: default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: same-origin`, so the browser itself refuses to load anything from a foreign host. `data:` SHALL be allowed for pictures only (a bot's icon, SEC-20). While the file viewer is on (REL-57), the CSP SHALL also have `frame-src` with only the view host (SEC-16).

#### Scenario: Open the site
- **WHEN** a browser asks for `/`
- **THEN** the response has the three headers

#### Scenario: API answer
- **WHEN** a client calls an API endpoint
- **THEN** the response has the three headers

#### Scenario: Viewer on
- **GIVEN** the view host is `view.dalans.ir`
- **WHEN** a browser asks for `/`
- **THEN** the CSP also has `frame-src https://view.dalans.ir` and no other frame source

#### Scenario: Only pictures
- **WHEN** a page with this CSP tries a script, a style sheet and a frame from `data:`, and a picture from another host
- **THEN** the browser refuses each one, and shows a picture from `data:`

## ADDED Requirements

### Requirement: SEC-20 A bot's SVG can run nothing and load nothing
The client SHALL show a bot's SVG only as the picture of an `img`, never as a part of the page. It SHALL first parse it apart from the page and write a new text without `script`, `foreignObject`, elements that are not SVG, event attributes, and every address but a local `#id` and an embedded PNG, JPEG, GIF or WebP. No script of an SVG SHALL run and no request SHALL leave because of it, also when this cleaning misses something. Dalan SHALL have no address that serves it.

#### Scenario: Active content
- **WHEN** buttons have SVGs with `<script>`, `onload`, `<foreignObject>` with HTML, `<a href="javascript:...">`, and `<animate>` or `<set>` that writes `href` or `onclick`
- **THEN** nothing runs, the page's DOM has no part of them, the written text has none of them, and the plain shapes beside them still show

#### Scenario: Outside addresses
- **WHEN** SVGs name `https://example.test/x`, `//example.test/x`, `/api/me` or `file:///etc/passwd` in `href`, `xlink:href`, `xml:base`, a `url()`, an `@import`, an `@font-face`, `<?xml-stylesheet?>` and `feImage`
- **THEN** the browser makes no request at all, and the written text has none of these addresses

#### Scenario: The second wall
- **GIVEN** the cleaning is skipped in a test
- **WHEN** the same SVGs are shown the same way, in Chromium and in WebKit
- **THEN** still nothing runs and no request leaves

#### Scenario: Names that clash
- **GIVEN** two SVGs that both have the class `a` and the id `b` with other colours, and the page has an element with the id `b`
- **WHEN** they show side by side
- **THEN** each has its own colours and the page does not change

### Requirement: SEC-21 An icon cannot freeze the chat
The client SHALL refuse an SVG before it is parsed when it has an internal DTD or an `ENTITY`, and before it is drawn when its local links (`use`, masks, patterns, markers, clips, filters, gradients) go in a circle or would draw more than 10,000 elements. A refused icon SHALL show the button's text (CLI-234). The rest of the chat SHALL stay usable.

#### Scenario: Entities
- **WHEN** an SVG has a DTD with nested entities, or an entity that names a file
- **THEN** the button shows its text in under a second and nothing is opened

#### Scenario: Copies of copies
- **WHEN** an SVG has 30 levels of `use` with two copies each, and another has the same with masks named in a `<style>`
- **THEN** neither is drawn, both buttons show their text, and the chat answers a press in under a second

#### Scenario: A circle
- **WHEN** a `use` points to a group that holds it
- **THEN** the button shows its text

#### Scenario: A usual logo
- **WHEN** an SVG has 40 uses of 5 gradients and a symbol used 20 times
- **THEN** it is drawn

## REMOVED Requirements

### Requirement: SEC-17 An uploaded icon is never served or drawn as it came
**Reason**: there is no upload. The client cleans an SVG and draws it isolated (SEC-20, SEC-21).
**Migration**: none. Text, filters, animation and embedded pictures, which the upload refused, now show.

### Requirement: SEC-18 The converter is alone in a locked room
**Reason**: the server draws no picture, so there is no converter.
**Migration**: OPS-31 removes its units from the server.

### Requirement: SEC-19 Uploads of icons cannot use up the server
**Reason**: there is no upload and no converter.
**Migration**: a send is limited by SEC-01 and REL-83, a page of messages by REL-86.
