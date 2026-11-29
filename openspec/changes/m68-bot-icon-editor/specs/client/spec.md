## MODIFIED Requirements

### Requirement: CLI-50 Bot icons
The bot icon (REL-51) SHALL show in the chat header, the chat list, My bots, the bot's page and the showcase, round, at `?v=<icon_version>`; with no icon, or one that fails to load, the first letter. The picker SHALL take PNG, JPEG or WebP and then open the icon editor: the picture under a round frame, with a checkerboard where nothing is drawn, moved with a drag and zoomed with a slider, − and + buttons, two fingers or the mouse wheel. It SHALL start on the middle square. Zoom SHALL go from the picture's long side at half the frame to 4 times the start; a side bigger than the frame always covers it, a smaller one stays inside it, and what the picture does not cover is transparent. It SHALL work on a phone and move with the pointer in a right-to-left page. "Set icon" SHALL upload the frame as 512 by 512 fit to `max_bot_icon_kb`: a transparent result as PNG, else WebP; an opaque one, or one that fits neither way, as a JPEG on white with lower quality until it fits. Cancel or Esc SHALL upload nothing.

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
