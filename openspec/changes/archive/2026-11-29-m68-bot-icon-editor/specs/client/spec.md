## MODIFIED Requirements

### Requirement: CLI-50 Bot icons
The bot icon (REL-51) SHALL show round wherever the bot shows, at `?v=<icon_version>`; with none, or a failed load, the first letter. A picked PNG, JPEG or WebP SHALL open the icon editor: a round frame, drag to move, zoom from the long side at half the frame to 4 times, starting on the middle square; what the picture does not cover is transparent. "Set icon" SHALL upload 512 by 512 within `max_bot_icon_kb`: transparent as PNG, else WebP; else a JPEG on white.

#### Scenario: No icon
- **WHEN** a bot with `icon_version` 0 is in the chat list
- **THEN** its row shows the first letter and asks for no image

#### Scenario: Square cut
- **WHEN** the builder picks a 1200 by 800 picture and taps "Set icon" without a change
- **THEN** the upload is a 512 by 512 JPEG of the middle 800 by 800, at most `max_bot_icon_kb`

#### Scenario: Transparent picture
- **WHEN** the builder picks a PNG with a transparent ground and sets it
- **THEN** the upload is a PNG with the same transparency when it fits `max_bot_icon_kb`, else a WebP that fits; never a JPEG on white while one of them fits

#### Scenario: Zoomed out
- **WHEN** the builder picks an opaque picture, zooms all the way out and taps "Set icon"
- **THEN** the picture is half the icon's width in its middle, the rest is transparent, and the upload is a PNG

#### Scenario: Move and zoom
- **GIVEN** the editor in a right-to-left page on a phone
- **WHEN** the builder zooms in and drags to the right
- **THEN** the picture moves to the right and the frame shows the new part; the frame and the buttons fit the screen

#### Scenario: Cancel
- **WHEN** the builder taps Cancel or presses Esc in the editor
- **THEN** the editor closes and the bot keeps its icon
