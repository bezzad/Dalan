# m166: a Windows hint on the add-passkey page

## Why
Owner (2026-12-07): a friend on Windows kept getting "Cancelled, or it took too long" on the add-passkey page and took
it for an old link. The links were fine: Windows had no "Windows Hello" choice (no PIN), and normal Chrome tried only
Google Password Manager.

## What changes
- SITE-59: on Windows, after the owner's own failed try, the page shows a hint in Persian and English: pick Windows
  Hello, or set a Windows PIN first, or open a new link in Edge.

## Not changing
- No new setting. The link, its life and the passkey options stay as they are.
