## Why

The admin inbox got the same "new site" notice many times. SITE-25 sent one for each new `sites.sites` row, and a deleted site is a new row again when a running agent connects (on 2026-12-26 one builder deleted two sites several times while the agent ran: 16 notices).

## What Changes

- One notice per builder and site name, ever: after a delete and a new claim, a restart, or two claims at once. Another builder with the same name sends one again.
- The names are kept in `sites.site_notices`. The migration fills it from the sites that exist. An account merge (AUTH-46) takes the names to the kept account.

Not in this change: demo notices, the agent making a deleted site again, the old notices in the inbox.

## Capabilities

### New Capabilities

### Modified Capabilities

- `sites`: SITE-25.

## Impact

`src/Sites/Dalan.Sites` (`NewSiteNotice.cs`, `SiteHoldings.cs`, one migration). No new setting, no API change.
