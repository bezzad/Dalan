## MODIFIED Requirements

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

#### Scenario: Words that only look unsafe
- **WHEN** an SVG has `filter="none"`, `style="marker:none;filter:none"`, the id `icon@2x`, or `data-name="Layer @2x"`
- **THEN** the answer is 201 and the shape is drawn; `filter:blur(9px)`, or an outside address in any of them, stays 400 `unsafe_icon`
