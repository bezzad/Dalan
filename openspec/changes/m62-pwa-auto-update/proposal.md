# m62: installed apps take a new release by themselves

## Why
The owner (2026-11-29): the new bot chat page shows in the browser, but an installed app or a bot shortcut on the
phone still shows the old one. A phone keeps an installed app open in the background for days, so the page never
loads again, and `sw.js` does not change between releases, so the browser sees no new worker.

## What changes
- CLI-124 (new): the build writes a hash of the client into `sw.js`. The app asks for a new worker each time it comes
  back to the screen and when it is back online; the new worker takes over and the page loads again, at once if nobody
  is typing, else when the page is hidden. A server-only release changes no hash and reloads nobody.
- No new settings.
