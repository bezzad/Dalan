# m369: Dalan Console as the third product

## Why
Dalan has three things a person can use: bots, sites and Dalan Console. The site shows only the first two as products. The
console is a small line on `/guide` and a button in My apps, so a visitor never learns that it exists. The owner approved
making it a first-class product (2026-12-24).

## What Changes
- A product page for the console at `/console`, with real pictures.
- The home page shows three products, and a part about the console.
- The showcase has a part "From Dalan" with the console.
- `/guide/console` becomes one full journey, from the account to the first chat on a phone.
- The header gets a fourth link, "Console".
- Each public page gets its own title and description. The site gets `/sitemap.xml` and `/robots.txt`. `/llms.txt` tells AI
  agents about the console.
- One set of real product pictures, made in GitHub Actions from the real console page with demo data (built in the first PR of
  this change).

No new setting. `Admin:SiteUrl` (ADM-15) gives the addresses in the sitemap and in the page tags.

## Capabilities
### Modified Capabilities
- `client`: CLI-26, CLI-42, CLI-104, CLI-109, CLI-136, CLI-162, CLI-180 change; CLI-198 to CLI-204 are new
- `admin`: ADM-15 changes; ADM-35 is new

## Impact
The client's public pages and guides, the host's list of client pages, the Admin public pages, docs. In the agent only two
colours and arrows of the console's stylesheet (`design.md` section 5), so one automatic agent release.
