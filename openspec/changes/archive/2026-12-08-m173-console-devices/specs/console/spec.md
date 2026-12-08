## ADDED Requirements

### Requirement: CON-96 Add a device from the console's Settings
The console's Settings SHALL have the row "Add a device" (with the note "A QR for your other phone or computer") in the group of the app. It SHALL open `/.dalan/passkey/device` (SITE-61) in the same tab.

#### Scenario: The desktop
- **WHEN** the owner taps Settings > "Add a device" on the phone
- **THEN** the device page opens with a QR that the desktop can open
