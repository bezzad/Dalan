# m80: An app behind Dalan can trust what reaches it

## Why
Owner (2026-11-30), from bringing the ArcaneBot web console up behind `shell.dalans.ir` in mode passkey: the console could
not tell a request that passed the owner's passkey from any other request on its port. Dalan sent no proof (no header, no
user), said `X-Forwarded-Proto: http` for an https visit, the agent hung after a network drop, had no proxy for a firewall
that blocks Dalan, and a site made in My apps was silently offline until it was added on the computer. The console needed a
Linux-only workaround (`/proc/net/tcp`, polling its own public address). A customer has no such way.

## What changes
- SITE-37: in mode `passkey` the site gets who and when: `X-Dalan-User` (the owner's id for this site, the same as Dalan's
  login gives it, SITE-26), `X-Dalan-Name` and `X-Dalan-Auth-Time` (Unix seconds of the passkey check). A visitor's own
  copies are always dropped.
- SITE-38: `X-Forwarded-Proto` is the visitor's real scheme: the host reads it from `Dalan:TrustedProxies` only (the front
  proxy ends TLS).
- AGT-20: a site in `dalan.json` may have `"headers": {"X-App-Key": "@/path/to/file"}`. The agent adds them to every visitor
  request of the site and drops the visitor's copies. The value never leaves the computer, so the app can trust a request
  that has it.
- AGT-21: the agent never hangs: a WebSocket connect has 20 s, a link with no pong for 20 s is dead, and the log says
  "Online again." when the sites are back.
- AGT-22: `"proxy"` in `dalan.json` (http, https, socks4, socks4a, socks5); without it the system's proxy as before. When
  Dalan cannot be reached the agent says once how to set it.
- AGT-23: `dalan status` names the sites of the account that this computer does not serve, with the command to serve them.

## Decisions (owner reviews)
- No new setting: the timeouts are the agent's own (rule 4 is for the server); 20 s matches the keep-alive interval.
- AGT-20 is on the agent, not the server: a secret the server adds would be one more thing to leak; one that never leaves the
  home computer proves the request came through the owner's own agent, whatever happens on the way.
