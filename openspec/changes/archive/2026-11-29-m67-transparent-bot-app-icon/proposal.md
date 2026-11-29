# m67: a bot's app icon keeps its transparency

## Why
The owner (2026-11-29): a bot installed as an app or a shortcut (phone, Ubuntu desktop) shows a white square around
its icon, though the picture given had a transparent ground. Two causes:
- CLI-50: the picker turned every picture into a JPEG on white before upload, so the transparency was lost.
- REL-54: the manifest had only an "any" icon. Android puts such an icon on a white plate; it needs a "maskable" one.

## What changes
- CLI-50: a picture with transparency is uploaded as PNG, else WebP (when PNG is over `max_bot_icon_kb`); only an
  opaque picture, or one that fits neither way, becomes a JPEG on white as before.
- REL-54: with an icon fit for an app, the manifest lists it twice: "any" as it is (transparency kept), and "maskable"
  as `/api/bots/{id}/icon-maskable.svg`: an SVG of the same size with the app's ground and the picture at 80% in the
  middle (the safe zone), its bytes as they are.
- An icon already saved as a JPEG on white stays so: the builder picks it again. An installed app takes the new icon
  only after it is installed again.
- No new setting.
