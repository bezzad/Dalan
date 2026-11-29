## MODIFIED Requirements

### Requirement: CLI-50 Bot icons
The bot icon (REL-51) SHALL show in the chat header, the chat list, My bots, the bot's page and the showcase, round, at `?v=<icon_version>`; with no icon, or one that fails to load, the first letter. The picker SHALL take PNG, JPEG or WebP, cut the middle square to 512 by 512 and fit `max_bot_icon_kb`: a transparent picture as PNG, else WebP; an opaque one, or one that fits neither way, as a JPEG on white with lower quality until it fits.

#### Scenario: No icon
- **WHEN** a bot with `icon_version` 0 is in the chat list
- **THEN** its row shows the first letter and asks for no image

#### Scenario: Square cut
- **WHEN** the builder picks a 1200 by 800 picture
- **THEN** the upload is a 512 by 512 JPEG of the middle 800 by 800, at most `max_bot_icon_kb`

#### Scenario: Transparent picture
- **WHEN** the builder picks a PNG with a transparent ground
- **THEN** the upload is a PNG with the same transparency when it fits `max_bot_icon_kb`, else a WebP that fits; never a JPEG on white while one of them fits
