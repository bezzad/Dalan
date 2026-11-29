# m63: plain words for beginners

## Why
The owner (2026-11-29): Dalan is for beginners who want to put a site or a bot online, for example from a Raspberry Pi.
They do not need words like "long polling". Remove every technical word about how Dalan works inside, and write very
simply so the user is not confused.

## What changes
- CLI-126 (new): beginner texts (landing, about, FAQ, plans, what you get, security list, guide steps, empty states,
  the Login with Dalan switch) use plain words in Persian and English. No "long polling", "getUpdates", "relay",
  "tunnel", "public IP", "connects out", "proxy", "hash", "rate limit", "proof of work", "Web Push", "subdomain" or "agent".
  Developer pages (`/llms.txt`, Bot API reference, code samples, the AI prompt) stay exact.
- CLI-26 (changed): the bot card picture says "your computer · at home", not "outgoing only"; the plans are "bots" and "sites".
- The switch "Require login on the proxy" is now "Visitors log in with Dalan first" (SITE-26 is the same).
- The hero, the closing call, the page description and the manifest name both bots and sites (owner, 2026-11-29).
- No new settings.
