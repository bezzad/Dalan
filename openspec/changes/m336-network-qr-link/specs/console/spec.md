## ADDED Requirements

### Requirement: CON-361 A QR scan that works on every browser
Settings › Network SHALL read a V2Ray QR code in the page: with the browser's own QR detector when it has one, else with
a decoder kept in the console (no other host). Next to **Scan QR with camera** it SHALL offer **Choose QR photo**, which
reads a photo or screenshot of the QR. A failure SHALL say its reason (not a secure address, camera denied, no camera,
camera in use, no QR in the photo, photo not opened) and what to do instead. The read text SHALL go into the field, and
the camera SHALL stop when the scan ends.

#### Scenario: iPhone with no QR detector
- **GIVEN** a browser with no `BarcodeDetector`, as Safari and the iPhone app
- **WHEN** the owner scans the QR with the camera, or chooses its screenshot
- **THEN** the link is in the field and recognized

#### Scenario: Camera refused
- **WHEN** the owner did not allow the camera
- **THEN** the page says the camera was denied, how to allow it, and that a QR photo works too

#### Scenario: No QR in the photo
- **WHEN** the chosen photo has no QR code
- **THEN** the page says no QR was found and to choose a sharper photo or paste the link

### Requirement: CON-362 A clear link field
The V2Ray "Link or JSON" field SHALL show made-up samples of each kind (vless, vmess, trojan, ss and a JSON with
`outbounds`), never a real address, id or key, and a help line that says what to paste and where to copy it. While the
owner types or pastes, it SHALL say what the text is (the link's kind, or a JSON's supported outbound) or why it is not
recognized (no link, an unsupported kind, an incomplete link, more than one line, invalid JSON, no supported outbound),
showing only the kind and the reason. Continue SHALL keep the form and say what is missing when the name or the link is
not ready; the console still checks the link in full (CON-338).

#### Scenario: A pasted link
- **WHEN** the owner pastes a complete vless link
- **THEN** the field says "VLESS link recognized"

#### Scenario: Something else
- **WHEN** the owner pastes a hysteria2 link and presses Continue
- **THEN** the field says hysteria2 is not supported and which links are, the form stays and nothing is sent
