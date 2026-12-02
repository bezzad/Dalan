## 1. Spec
- [x] 1.1 Proposal, design and delta specs (SITE-46 to SITE-52, AUTH-55, ADM-33, CLI-157, CLI-161)

## 2. Server
- [x] 2.1 Failing tests: host check and refused names, SiteOf with an own host, tls yes and no (unit)
- [x] 2.2 Failing tests: add, check with a fake DNS, unique host, limit per site, rate limit, remove, recheck turns off, site delete, admin list and remove, Dalan login and passkey on an own host, return address (integration)
- [x] 2.3 Migration `sites.domains`; settings in appsettings.json and the admin catalog
- [x] 2.4 `Domains/`: host check, store and in-memory map, DNS lookup (DnsClient), certificate probe, endpoints, recheck job
- [x] 2.5 Routing, tls check, login gate on the request's host, passkey redirect, AUTH-55

## 3. Client
- [x] 3.1 Failing client tests (records, states, guide steps, polling)
- [x] 3.2 "My domain" card on the app page; `/guide/domain`; admin overview card; texts in Persian and English
- [x] 3.3 Browser test and screenshots (light, dark, fa, en, desktop, phone)

## 4. Docs and gate
- [x] 4.1 DESIGN.md, ARCHITECTURE.md, PAGES.md, UI.md, llms.txt
- [ ] 4.2 CI green on GitHub; review the whole diff; merge; archive m112; deploy; `Sites:PublicIPv4` on the server
