## Decisions

- **One place for the words**: `Passkeys/texts.json`, one block per language. The server puts only the page's own block into the page, so the other language is nowhere in it. The browser tests read the same file.
- **The cookie** is `__Secure-dalan_lang` with `Path=/.dalan`. `__Host-` needs `Path=/`, which would send it to the user's app. The browser never sends this one to the app, and the proxy also drops it. It is host-only, `HttpOnly`, `SameSite=Lax`, and holds only `fa` or `en`.
- **Any GET under `/.dalan/passkey` with a good `lang` sets the cookie**, also when it answers with a redirect. So the language goes through the login round trip with no extra part in `r`, in a signed state or in a one-time link.
- **`/.dalan/passkey/open?lang=fa`** keeps the language and goes to `/`. "Open console" must not go to the login page itself: a browser with a session would be asked for its passkey again.
- **The button** reads the same page in the other language (a plain GET, which has no effect but the cookie) and changes only the texts. The script goes on: the token in its memory, the typed name, the open passkey window, the QR and its time all stay.
- **The way back from Dalan's login** brings the language chosen on dalanet.ir only when the host has no choice of its own: the person started on that host's page, in the language they see there. dalanet.ir adds it only when the person chose it there, because its start language is Persian for everyone.
- **The QR's link** carries the language of the page that shows it. The answer has the same one-time link in both languages, so the button needs no new link. The console sends its own language: only the console knows it (it keeps it in the browser), which is why `settings.js` of the agent changes by one line. An older agent sends none; then the host's choice is used.

## Paths to these pages

| From | How the language gets there |
|---|---|
| My consoles, console guide, chat header, app page, site guide: Open console | `/.dalan/passkey/open?lang=` |
| My consoles, app page: Add a device | `/.dalan/passkey/device?lang=` |
| Bot check (settings, chat) | `/.dalan/passkey/bot?lang=…#token` |
| "Log in with Dalan" and back (SITE-39) | the cookie; else `lang` on `/.dalan/callback` |
| The gate of a passkey site (SITE-29, SITE-36), login and back | the cookie |
| QR and Copy link of the device page and of the console's Settings > Devices | `/.dalan/passkey/register?lang=…#token` |
| `dalan console setup`, `dalan passkey link`, `sendPasskeyLink` of a bot, the lock's approve address | no language is known there: the cookie, else `Accept-Language` |
