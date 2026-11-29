## MODIFIED Requirements

### Requirement: CLI-50 Bot icons
The bot icon (REL-51) SHALL show in the chat header, the chat list, My bots, the bot's page and the showcase, round and cut to fill, at `?v=<icon_version>`; with no icon, or one that fails to load, the first letter. The picker on `/bots/new` and the bot's page SHALL take PNG, JPEG or WebP, cut the middle square to 512 by 512 and fit it in `max_bot_icon_kb`. A picture with transparency SHALL stay transparent: PNG, else WebP at the first quality that fits. Only an opaque picture, or one that fits neither way (or a browser that cannot write WebP), SHALL become a JPEG on white, its quality lowered until it fits.

#### Scenario: No icon
- **WHEN** a bot with `icon_version` 0 is in the chat list
- **THEN** its row shows the first letter and asks for no image

#### Scenario: Square cut
- **WHEN** the builder picks a 1200 by 800 picture
- **THEN** the upload is a 512 by 512 JPEG of the middle 800 by 800, at most `max_bot_icon_kb`

#### Scenario: Transparent picture
- **WHEN** the builder picks a PNG with a transparent ground
- **THEN** the upload is a PNG with the same transparency when it fits `max_bot_icon_kb`, else a WebP that fits; never a JPEG on white while one of them fits
