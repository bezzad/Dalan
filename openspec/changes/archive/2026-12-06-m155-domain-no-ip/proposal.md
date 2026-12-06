# m155: an own domain never points at a Dalan IP address

## Why
Owner (2026-12-07): the domain guide told builders to add an A record with the server's IP for a main domain. Dalan will
move to other servers and its IP will change; a thousand builders cannot be asked to change their DNS. A builder's domain
SHALL never point at an IP address of Dalan. This is a red line of the site.

## What changes
- SITE-48: every own domain, a main domain too, gets one pointer: a CNAME to `<name>.<Sites:Domain>`. For a main domain
  (`@`) the DNS service must take a CNAME there (CNAME flattening, ANAME or ALIAS; ArvanCloud and Cloudflare do).
- Check: the pointer is right when the CNAME chain has `<name>.<Sites:Domain>`, or (a flattened main domain, no CNAME seen)
  every IPv4 of the host is an IPv4 that `<name>.<Sites:Domain>` has now. No address is kept in settings, so a move of the
  server needs nothing from builders.
- `Sites:PublicIPv4` and the error `apex_not_supported` are removed. The guide and the domain field never show an IP.

## Not changing
- No new setting. A setting removed: `Sites:PublicIPv4`.
