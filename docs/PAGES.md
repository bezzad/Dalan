# Pages

Every page of the web app, where its code is, and who sees it. Keep this list current when a page is added or removed.
Addresses come from `client/src/pages.ts` (`pageFor`) and `client/src/settings/model.ts` (`sections`, `dashboardTarget`).
The host serves only the addresses in `src/Dalan.Host/ClientApp.cs` (`MapClientPage`). A new public page also gets its title and
description in `client/src/heads.ts` (CLI-203); the host puts them in the page source and lists the page in `/sitemap.xml` (ADM-35).

## Public (`client/src/public.ts`, texts in `pages.ts`)

| Address | Page | Notes |
|---|---|---|
| `/` | Landing | what Dalan does, the products: bots and sites as cards, then the console part (CLI-201), "Try it" (CLI-26); "Log in" here stays here after the login unless `?next=` asks for an internal path (CLI-63, CLI-186) |
| `/console` | Dalan Console, the product page: what it does as a scroll story, a real case, safety, the start; its button opens `/guide/console` (CLI-199) | `consolePage.ts`, with `story.ts` and `shots.ts`; the header, the footer |
| `/showcase` | Showcase | titled “Built by our customers”; equal cards under Sites and Games, which the admin keeps (`GET /api/public/showcase`, ADM-36), with the picture of the page's language (CLI-213), separate sign-in integrations from `client/public/built-with-dalan.json` (`built.ts`, CLI-197, CLI-192), then admin-approved bots in the admin's order (CLI-28); last, apart from the customers' work, Dalan's own console with real pictures and one button to `/guide/console` (`fromDalan.ts`, CLI-202) |
| `/guide` | Guide | three equal cards: bot, site, console (CLI-180); a button to Login with Dalan |
| `/guide/bot` | Bot setup flow; `?bot=<username>` chooses a bot (CLI-147), `?mode=ai` the With AI way (CLI-149) | `setupGuides.ts`, `setupFlow.ts` (CLI-111) |
| `/guide/site` | Site setup flow; `?site=<name>`, `?mode=ai` as above | needs login and a builder (CLI-66) |
| `/guide/domain` | Own domain guide; `?site=<name>&domain=<host>`: the records, then a live box (TXT, pointer, HTTPS) that checks by itself (CLI-161) | `domains.ts`; needs login and a builder; in the Documentation menu of My apps and an app's page |
| `/guide/console` | Console guide, the whole way in: account, address, install (the one system picker: Linux, Pi, macOS, Windows; CLI-180, CON-84), key, the one command `dalan console setup --name <name>`, passkey, a live box with Open console, AI accounts, Secure Connection, the phone and other devices (CLI-182), the first project and a check; then help for real error messages and questions (CLI-162) | `consoleGuide.ts`, words in `consoleGuideText.ts`, pictures from `shots.ts`; everyone reads every step, a key and the live box need login and a builder; `/console`, the Console button, `/guide` and the Documentation menus open it |
| `/guide/login` | Login with Dalan guide | `loginGuide.ts` steps, `loginReference.ts` and `loginDocs.ts` for the bilingual reference, quick start and runnable examples (CLI-97, CLI-191, CLI-194) |
| `/faq`, `/about`, `/privacy` | text pages | |
| `/contact` | start a support conversation through the footer | visitor or signed in |
| `/support`, `/support/{id}`, `/support/verify` | conversation list, one conversation, guest email proof | owner or verified guest for a thread |
| `/changelog` | Changelog: every release of main, newest first, fixes tagged | `public.ts`; `changelog.json` made by `client/build.mjs` from the code history (CLI-145); footer, Resources |
| `/privacy-preferences` | Privacy preferences: Reject all, Accept all, what each cookie and key keeps | `consent.ts` (CLI-132); the cookie pill's gear and the footer link here |
| `/oauth/authorize` | Login with Dalan consent, including the app identity, return host and callback mismatch details | `authorize.ts` (AUTH-41) |
| `/oauth/logout` | Login with Dalan logout: "Log out of Dalan too?", Yes ends Dalan's session, then back to the app | `public.ts`; logged in or not (AUTH-64) |
| `/verify-email` | The email proof link | `public.ts`; logged in or not (CLI-119, AUTH-49) |
| `<site>/.dalan/passkey`, `<site>/.dalan/passkey/register#<token>` | Passkey login (asks for the passkey at once in every browser; when none is found and the owner has no passkey yet, a browser with no device mark goes on to Dalan's login, `/.dalan/passkey/add`, SITE-39, SITE-54, SITE-55, SITE-60) and "Add a passkey for this device" (logs in instead when the password manager already has one, SITE-56), on a site's own host | served by the site proxy (`src/Sites/Dalan.Sites/Passkeys/PasskeyPage.cs`, script `passkey.js`), not the PWA (SITE-29 to SITE-31, SITE-39, SITE-54 to SITE-56) |
| `<site>/.dalan/passkey/bot` | Confirms a bot check and returns to the bot dashboard for settings or the chat for unlock (SITE-65, REL-72) | `PasskeyPage.cs`, `bot.js` on the console site |
| `<site>/.dalan/passkey/device` | Add a device: for a browser logged in with the owner's passkey, a QR of a one-time link (a few minutes, `Sites:PasskeyQrMinutes`), New code, Copy link, and the code field that approves a computer (SITE-61, SITE-62) | served by the site proxy; the console runs the same calls inside its Settings › Devices (CON-167); opened by My consoles and an app's page (CLI-181, CLI-142) |
| `<site>/.dalan/passkey/open` | No page: keeps the language of `?lang=` and goes to the site's `/` (SITE-75). My consoles, My apps, the guides and the chat's Console button open a passkey site here | `PasskeyGate.cs` |
| Language of the four passkey pages (`<site>/.dalan/passkey…`) | One language on a page (SITE-75): `?lang=fa` or `?lang=en` of the link, else the cookie `__Secure-dalan_lang` of that host, else the browser's. The globe button changes it in place (SITE-76). Words: `texts.json` | `PageLanguage.cs`, `language.js` |
| `/@<bot>` | Chat with a bot; a name with no bot shows the Not found page (CLI-173); a bot with Login with Passkey shows its owner one card, "Confirm with passkey", until the check on their console site (CLI-188). A message's menu deletes it (CLI-224) and the bot's details clear the chat (CLI-225) | `chat.ts`, full screen, outside the dashboard |
| any other | Not found: the approved tunnel WebP with localized accessible 404 (CLI-40) | `public.ts` `notFoundSection`, `tunnel.ts` |

## Dashboard (`client/src/settings/index.ts`), signed in

| Group | Address | Page | Who |
|---|---|---|---|
| Workspace | `/dashboard/chats` | Chats (`bots.ts`) | everyone |
| Workspace | `/dashboard/bots`, `/dashboard/bots/new`, `/dashboard/bots/<name>` | My bots (`builder.ts`), with the Button icons card on each bot’s page (`ownerIcons.ts`, CLI-227, CLI-228); With AI and a bot's "Run it" open the guide (CLI-150); a builder with no console sees the console card and Install console (CLI-183); Login with Passkey is disabled on public bots. A successful activation shows recovery codes once (CLI-187, CLI-189) | everyone; a non-builder sees the next step (CLI-23) |
| Workspace | `/dashboard/apps`, `/dashboard/apps/<name>` | My apps (`apps.ts`) lists sites and independent login apps, with registration and the Console button (CLI-162). A site row opens the app's page (`appPage.ts`: start command, its requests (CLI-156), Run it, My domain (CLI-157), Login with Dalan with its rules, preview, endpoints (`oauthCard.ts`, CLI-190), Test login and recent sign-ins (`oauthDebug.ts`, AUTH-76) and "Add a device" for a passkey site (CLI-142), Delete; CLI-140, CLI-150) | everyone; same next step |
| Workspace | `/dashboard/apps/dln_<id>` | Independent Login with Dalan app (`loginApps.ts`, CLI-190, AUTH-56). Fixed type, logo, name, description, login and logout URLs, scopes, credentials, rules, connection details, Test login, recent sign-ins and deletion | owner with builder or admin access |
| Workspace | `/dashboard/consoles` (`/consoles`) | My consoles (`consoles.ts`): the Add a device help once, then each console with its state badge, Open console, Add a device (the device page) and, when not locked to its computer, a note box with the sentence and `dalan console setup` on its own line (CLI-181, CLI-195, CLI-196); in the user menu and the side menu only with a console | everyone; same next step |
| Account | `/dashboard/profile` | Profile: username, phone, email, delete account | everyone |
| Account | `/dashboard/security` | Login and security: password, 2FA, sessions | everyone |
| Account | `/dashboard/inbox` | Inbox: every notice, read and unread, delete, clear all (`settings/inbox.ts`, CLI-127) | everyone |
| Account | `/dashboard/notifications` | Web Push on this device | everyone |
| Account | `/dashboard/preferences` | theme, language, calendar | everyone |
| Building | `/dashboard/keys` | Access keys, the AI prompt (`agents.ts`) and the beta agent switch (CLI-159) | builder or admin |
| Admin | `/dashboard/admin` | Overview: counts, site statistics, agent updates (CLI-158), own domains with Remove (ADM-33) | admin |
| Admin | `/dashboard/admin/requests` | a button to Showcase, the showcase requests, then builder requests if any (CLI-118) | admin |
| Admin | `/dashboard/admin/showcase` | Showcase: the sites, games and bots of the public page in its order; add, edit, move, remove, one picture or one for each language (`adminShowcase.ts`, `showcasePictures.ts`, CLI-209 to CLI-212, CLI-214) | admin |
| Admin | `/dashboard/admin/users`, `/users/<id>` | users table, one user | admin |
| Admin | `/dashboard/admin/bots`, `/bots/<id>` | bots table, one bot | admin |
| Admin | `/dashboard/admin/messages`, `/dashboard/admin/messages/{id}` | support inbox and conversation reply (CLI-177); each bell notice opens its conversation (ADM-34) | admin |
| Admin | `/dashboard/admin/settings`, `/settings/<topic>` | the topics and a search over every setting; one topic (`adminSettings.ts`, `settings/topics.ts`, CLI-83) | admin |
| Admin | `/dashboard/admin/access`, `/audit`, `/backup` | access log, audit log, backups (download, restore, delete, what the daily backup keeps) | admin |

An admin without 2FA sees only its set-up on admin pages (SEC-15). An admin address for anyone else is "Not found".

## Development

| Address | Page | Who |
|---|---|---|
| `/design-system` | Production UI examples, themes and directions | Development hosts and the browser fixture server |

## Old addresses (kept only as redirects, for bookmarks and old links)

`/chats`, `/bots...`, `/apps`, `/account`, `/account/<section>`, `/admin` move into `/dashboard/...` (CLI-81).
`/account/builder` and `/dashboard/builder` open My bots (m56).

## Removed (do not bring back)

- Builder ("Developer") page, 2026-11-28 (m56): it only said "your phone is verified". A verified phone is enough to
  build (AUTH-39), so My bots and My apps say what is missing.
- The old admin Showcase page, 2026-11-28 (m56): the review of showcase requests is on Requests. The present Showcase page
  (m379) is another one: it manages what is already public.
