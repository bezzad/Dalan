# m70: Cookie notice and privacy preferences

## Why
The owner (2026-11-29) asked for a cookie notice like ngrok's: a small pill at the bottom, "We use cookies", with a
gear, Reject (✕) and Accept (✓). The gear opens a privacy preferences page with Reject all, Accept all, a Required group
that is always on and an Optional group.

Audit of what dalanet.ir keeps in the browser (2026-11-29):
- Cookies, all HttpOnly, `__Host-`, first party: `__Host-dalan_session` and `__Host-dalan_refresh` (sign-in, AUTH-03,
  AUTH-08), `__Host-dalan_trusted` (only after "Don't ask for the code on this device", AUTH-44), `__Host-dalan_github`
  and `__Host-dalan_google` (a few minutes during a GitHub or Google login, against forged logins).
- Local storage: `dalan.theme`, `dalan.lang`, `dalan.calendar`, `dalan.returning` (CLI-36), `dalan.draft.*` (CLI-88).
  Session storage: `dalan.next` (CLI-63). The service worker keeps the app's own files for offline use.
- No analytics, advertising or tracking cookie. Page views are counted without a cookie (CLI-113, ADM-23).

So every item is required for the site to work or is a choice the person made. The page says so honestly: the Optional
group is empty and says why. Reject and Accept both keep the choice; the choice is kept so that a later optional item
starts off for someone who rejected.

## What changes
- CLI-131 (new): the cookie pill on every screen but a bot's chat and the preferences page, until a choice is made.
- CLI-132 (new): the `/privacy-preferences` page, linked from the pill's gear and the footer.
- The host serves `/privacy-preferences` (CLI-51). docs/PAGES.md and docs/UI.md list the page and the pill.
- No server change, no new settings.
