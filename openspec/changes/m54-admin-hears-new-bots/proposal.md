# m54: the admin hears of each new bot and each new demo

## Why
The owner (2026-11-28): anyone with a builder role can bring a site or a bot online. Bad content on one can get
dalanet.ir filtered or bring a court order, so the admin must know within seconds. SITE-25 already tells the admins of
each new permanent site name (inbox and push). A new bot and a new demo link said nothing.

## What changes
- REL-59 (new): each new bot (REST or MCP) adds a notice for every admin: `@username`, the name, the builder's name
  and id, and a link to the bot's admin page. The inbox pushes it at once (NTF-13), with the SMS fallback.
- SITE-25: a new demo link (SITE-18) also adds a notice; a reconnect to a live demo does not.
- No new setting, no client change (the bell inbox and push already exist, NTF-12, NTF-13, CLI-96).
