## Why

The owner (2026-12-25) wants to control the public showcase page from the admin panel: the order of its sites, games and bots, new ones and removals. Today sites and games come from a file in the client, so each change needs a release, and bots are listed by the age of the bot.

## What Changes

- A new admin page Showcase (`/dashboard/admin/showcase`): the public groups in the public order, with up, down, edit and remove, and New for a site, a game or a bot of the admin (CLI-209 to CLI-212). The requests stay on Requests (CLI-118).
- Sites and games move into the database of the Admin service, with their pictures (ADM-36 to ADM-38). The three present ones are moved once, with the same texts, pictures and order.
- Listed bots get a place in the list (REL-43). The admin moves, removes and adds their own public bots (ADM-39, ADM-40). A bot of another builder still needs the builder's request and the admin's approval (ADM-13).
- The public page looks as before; it reads the sites and games from the server (CLI-197).
- New settings: `Admin:ShowcaseNameMaxLength`, `Admin:ShowcaseTextMaxLength`, `Admin:ShowcasePictureMaxKb`, `Admin:ShowcasePictureMaxSide`.

## Capabilities

### New Capabilities

### Modified Capabilities

- `admin`: showcase sites and games, and the order of the listed bots.
- `relay`: the order of the public bot list.
- `client`: the admin Showcase page, the source of the public site and game cards.

## Impact

`src/Admin`, `src/Relay` (each with one additive migration), `client`, tests and docs. An older binary still works on the new schema: it ignores the new table and the new nullable column.
