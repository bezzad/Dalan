# m112: custom domains for sites (own domain with CNAME and TXT check)

## Why
DESIGN.md (section 11) promises "the app's site runs on a Dalan subdomain or the builder's own domain". Today only
`<name>.<Sites:Domain>` reaches a site: the proxy knows no other host and `/api/sites/tls` refuses a certificate for any
other host. The Caddyfile already takes every host with on-demand TLS, so only Dalan must learn the domains.

## What changes
- SITE-45 (new): table `sites.domains` (host unique across all sites, verify token, times); at most
  `Sites:CustomDomainsPerSite` per site; `Sites:CustomDomainsEnabled` turns the whole feature off.
- SITE-46 (new): a host must be a good public DNS name; Dalan's own hosts (site, Bot API, tunnel, sites domain, demo
  host, file view host and every name under them), IP addresses and single names are refused.
- SITE-47 (new): the owner adds a host, sees the records to add (CNAME `<host>` to `<name>.<sites domain>`, or A to
  `Sites:PublicIPv4` for a main domain, and TXT `_dalan.<host>` with the token), and presses Check. Only a matching TXT
  and a pointer at this site make it active. Checks are limited per user. Add, active and remove go to the audit log.
- SITE-48 (new): a verified host goes to its site, through the same proxy (login, traffic, limits); an in-memory map,
  no database call per request.
- SITE-49 (new): the certificate check (SITE-17) says yes to a verified host of an existing site.
- SITE-50 (new): a background job checks verified hosts again every `Sites:CustomDomainRecheckHours`; a host whose TXT
  or pointer is gone stops and the owner gets an inbox notice. A deleted site takes its hosts with it, with a notice.
- SITE-51 (new): login modes on an own host: public and Dalan's login work on the host itself; a passkey site sends
  the visitor to its `<name>.<sites domain>` address (the passkey belongs to the sites domain).
- AUTH-55 (new): a verified host of a site is also an allowed return address of its Login with Dalan.
- ADM-33 (new): the admin sees every own domain on the overview and removes any, audited.
- CLI-157 (new): "My domain" card on an app's page. CLI-159 (new): the domain guide `/guide/domain` with the live
  checks, like the site guide's waiting box.
- New settings: `Sites:CustomDomainsEnabled` (true), `Sites:CustomDomainsPerSite` (3), `Sites:CustomDomainRecheckHours`
  (24), `Sites:PublicIPv4` (empty: no main domains), `Sites:CustomDomainChecksPerMinute` (10),
  `Sites:CustomDomainDnsServers` (empty: the server's own), `Sites:CustomDomainLookupSeconds` (10),
  `Sites:CertificateProbe` (`127.0.0.1:443`; empty: no certificate check).
- New package: DnsClient 1.8.0 (TXT and CNAME lookups; .NET has none).
- Docs: DESIGN.md, ARCHITECTURE.md, PAGES.md, UI.md, llms.txt.
