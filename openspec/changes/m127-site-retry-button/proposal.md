## Why
After ⚙︎ Restart in the console, the tunnel is down for a moment and the phone app (PWA) shows Dalan's `site_offline` page. It has no way to reload, and an installed PWA has no browser reload, so the owner is stuck (owner, 2026-12-03).

## What changes
SITE-58 (new): the pages of a site that may answer next time (`site_offline`, `site_timeout`, `bad_answer`, `too_many_requests`) get one plain "Try again" button after the text that reloads the page. Pages that will not change (not found, login, passkey, too large) get none.

Also: the AI accounts card showed the text "null" above the list when there was more than one account (a `null` handed to `replaceChildren`); CON-41 now says there is none.

## Impact
`src/Sites/Dalan.Sites/Proxy/SitePages.cs`, `tests/Dalan.Sites.Tests`, `openspec/specs/sites`.
