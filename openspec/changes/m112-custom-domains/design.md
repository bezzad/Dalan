# m112 design: custom domains

## Context
The front proxy (Caddy) already takes every HTTPS host with on-demand TLS and asks `/api/sites/tls` first (OPS-15,
SITE-17). So nothing changes on the server set-up: Dalan learns which extra hosts belong to which site.

## Decisions
1. **One table, raw SQL**, like `proxy_logins` and the passkey tables: `sites.domains` (id, site_id with ON DELETE
   CASCADE, host unique, token, apex, created_at, verified_at, last_checked_at, last_error, stopped_at). The model
   snapshot does not change.
2. **Host check (SITE-47)**: trim, lower case, drop a last dot, IDN to punycode (`IdnMapping`). At least two labels,
   each 1 to 63 of `a-z 0-9 -` (not starting or ending with `-`), at most 253 in all, the last label not only digits,
   not an IP address, not `localhost` or `*.localhost`. Refused: the host of `Admin:SiteUrl`, of `Admin:BotApiUrl`, of
   `Sites:TunnelUrl`, `Sites:Domain`, `Sites:DemoHost`, the file view host, and every name under them.
3. **Main domain or subdomain**: at add time Dalan asks DNS for the SOA of the host. A host with its own SOA is a main
   domain (apex): a CNAME is not allowed there, so it needs an A record to `Sites:PublicIPv4`. With no answer, two labels
   is a main domain. With `Sites:PublicIPv4` empty a main domain is refused with `apex_not_supported` (use `www.`).
4. **Token**: 20 random bytes, base32 lower case, prefixed `dalan-`. Public (it is in DNS), so kept as it is. A host
   removed and added again gets a new token.
5. **Check (SITE-48)**, in this order, every part reported on its own:
   - TXT `_dalan.<host>` holds the token (`txt`). Records but no match: `txt_wrong`; none: `txt_missing`.
   - Pointer (`points`): the A lookup of the host shows a CNAME to `<name>.<sites domain>`, or, with
     `Sites:PublicIPv4` set, only A records equal to it and no CNAME to another site. A CNAME to another site's name:
     `points_other_site`; nothing: `points_missing`; other addresses (often a CDN in front): `points_elsewhere`.
   - Certificate (`certificate`), only once the first two pass: a TLS handshake to `Sites:CertificateProbe` with the
     host as SNI, the chain checked as a browser would. This also makes Caddy get the certificate. Empty setting: not
     checked, shown as done.
   A DNS error or timeout (`Sites:CustomDomainLookupSeconds`) is `dns_error`, never a no.
   TXT and pointer together set `verified_at` (and clear `stopped_at`): from then the host is routed. The certificate
   part is never stored; the guide asks again until it is ready.
6. **States** for the owner: `active` (verified), `failed` (it was active and the recheck stopped it; `last_error` says
   why), `waiting` (never active yet; `last_error` is a hint after a check).
7. **Rate limit**: checks per user per minute (`Sites:CustomDomainChecksPerMinute`, 10), in memory, a fixed one-minute
   window. Over it: 429 `too_many_checks`. The guide starts at 5 seconds and slows down to 60, so one open guide stays
   under the limit.
8. **Routing (SITE-49)**: `CustomDomains` keeps host to site name in memory, loaded at start and changed with every
   verify, stop and remove (and reloaded by the recheck job, so a site removed by an account delete or merge is seen).
   `UseSites` asks it after `SiteOf`. `Sites:CustomDomainsEnabled` false: no add, no check, no routing, no certificate.
9. **Recheck (SITE-51)**: a hosted job wakes every 10 minutes and checks the verified hosts whose `last_checked_at` is
   older than `Sites:CustomDomainRecheckHours`, TXT and pointer only. A definite no stops the host (verified_at null,
   stopped_at now, last_error) and tells the owner in the inbox (NTF-12) with a link to the app's page. A DNS error
   changes nothing; the next round tries again.
10. **Site delete**: the rows go with the site (cascade); the hosts leave the map and the owner gets one notice per
   host only when an admin deleted the site (the owner who deletes it knows).
11. **Login (SITE-52)**: the proxy login uses `Sites:Scheme://<request host>` as the return address, so the cookie and
   the callback stay on the host the visitor opened. Identity accepts it because `ISiteDirectory` now gives the
   verified hosts too (AUTH-55, `SiteLoginInfo.OtherUrls`). Passkeys are bound to the sites domain (relying party id,
   SITE-30), so on an own host a passkey site answers 307 to the same path on `<name>.<sites domain>`; the UI says so.
12. **Audit**: `site.domain.add`, `site.domain.verify`, `site.domain.remove` (owner or admin), `site.domain.stop`
   (the job, user 0 is not used: the owner's id, detail "recheck").
13. **Admin (ADM-33)**: a card on the admin overview after the site statistics: host, site, owner id, state, Remove
   (asks first). It needs the second factor like other admin removals (SEC-15).
14. **Client**: one module `domains.ts` draws the records, the states and the live checks; the app page card
   (CLI-157) and the guide page (CLI-161) both use it. The guide reuses `flow()`, `command()` and the `.waiting` look.

## Not done, on purpose
- No wildcard own domains (`*.example.ir`) and no IPv6 (`AAAA`) check: few need them, and both add risk.
- No automatic DNS set-up through a provider API.
