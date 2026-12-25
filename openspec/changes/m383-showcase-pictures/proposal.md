## Why

The owner (2026-12-25) saw that the English showcase shows Persian screenshots: every entry has one picture for both languages. A picture must be able to differ by language, for sites, games and bots.

## What Changes

- A site or game has one picture for both languages or one for each. The page shows the picture of its language, else the other one (ADM-41, CLI-213).
- The admin's form asks "One picture for both languages" or "A picture for each language" (CLI-214). Going back to one asks which picture stays.
- The admin can give a listed bot a showcase picture in the same way (ADM-42, REL-73). It takes the place of the round icon in the public list only; the bot's own icon does not change.
- Levelwise and Valorians get a real screenshot of their English opening screen. Hubertus Pilates has no English version and keeps its picture for both.
- No new setting: the picture limits of ADM-38 hold for each picture.

## Capabilities

### New Capabilities

### Modified Capabilities

- `admin`: pictures per language of the sites and games, and of the listed bots.
- `relay`: the showcase picture of a bot in the public list.
- `client`: the picture of the page's language, and the choice in the admin's forms.

## Impact

`src/Admin` and `src/Relay` (one additive migration each), `client`, tests and docs. An older program still works on the new schema: `picture` always holds a picture, and it ignores the new nullable columns and the new table.
