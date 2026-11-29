# m78: Passkey login for the owner's own sites

## Why
Owner (2026-11-29): a site served through Dalan (an admin page, a home dashboard, a private tool) should be open only to
its owner, with Face ID or Touch ID, and with nothing for a stranger to try. Today a site can only ask for Dalan's login
(SITE-26), and then every Dalan user gets in.

## What changes
- SITE-29, SITE-35, SITE-36: a third choice per site, next to "no login" and "Dalan login": "only me, with my passkey". The proxy lets no
  request through without the owner's passkey session: a page load goes to the passkey page on the site's own host
  (`/.dalan/passkey`), every other call and every WebSocket upgrade gets 401. A call that changes something from another
  origin gets 403 (all sites share the sites domain, so SameSite alone does not stop a sibling site).
- SITE-30: WebAuthn passkeys (Fido2NetLib). The relying party is the sites domain (`dalans.ir`), so one passkey of the
  owner opens all the owner's sites; Dalan's own domain cannot be the relying party of `*.dalans.ir` (WebAuthn rule). User
  verification (Face ID, Touch ID, PIN) is required, the key is a discoverable passkey, so iCloud Keychain syncs it.
- SITE-31: no open registration. Only a one-time link, alive `Sites:PasskeyLinkMinutes` (15), made by the owner from the
  CLI (`dalan passkey link`) or by the owner's own bot (`sendPasskeyLink`, TG-27). Many passkeys per owner.
- SITE-32: the session cookie `__Host-dalan_passkey`: host-only, HttpOnly, Secure, SameSite=Lax, `Sites:PasskeyLoginHours`
  (12). SITE-36: per site, paths that need a fresh passkey check (`Sites:PasskeyFreshMinutes`, 5).
- SITE-33: revoke all passkeys of the owner at once (`dalan passkey reset`): every session ends at once, a new link is printed.
- SITE-34: passkey calls are rate limited per address (`Sites:PasskeyCallsPerMinute`, 20) and every login, failed or not,
  is in the audit log; a login is in the access log (ADM-01).
- AGT-19: `dalan passkey link|reset|list|on|off`.
- TG-27: `sendPasskeyLink`: the owner's bot asks, and the link goes straight into the owner's chat with that bot; the bot
  never sees it.
- CLI-139: My apps: the switch "Only me, with my passkey" for each site.

## Decisions (owner reviews)
- Visitor WebSockets are not carried by the tunnel yet (SITE-08 drops `Upgrade`). The gate still answers an upgrade
  without a session with 401 and one from another origin with 403, so the rule holds when they are carried.
- The site does not get the owner in a header (YAGNI): only the owner can be there.
- The site's own code runs on the same host as `/.dalan/passkey`; that is the owner's own code.

## New settings
`Sites:PasskeyLinkMinutes` (15), `Sites:PasskeyLoginHours` (12), `Sites:PasskeyFreshMinutes` (5),
`Sites:PasskeyCallsPerMinute` (20), `Sites:PasskeyStateMinutes` (5).
