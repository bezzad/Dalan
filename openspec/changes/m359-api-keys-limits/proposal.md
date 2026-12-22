# m359: keys and limits in front of an API

Status: plan only

**Waits for the owner's decision.** The landing page lists this item as "Soon", but no approval of the feature was found in
docs/DESIGN.md. Do not start before the owner says yes. If the owner says no, the landing item goes and this plan is deleted.

## Why
A builder who gives an API to others needs to know who calls it and to stop one caller from using it all. Dalan could do
both before a request reaches the home computer.

## What Changes
- The owner of a site can turn on API keys for it, and make, name and delete keys.
- Each key can have a limit of requests per minute.
- The app gets the name of the key, never the key.

To decide: is it worth it beside the password of m357, and is one limit per minute enough? New settings (starting values
for review): `Sites:ApiKeysPerSite` (50), `Sites:ApiKeyRequestsPerMinute` (60, the start value of a new key).

## Capabilities
### Modified Capabilities
- `sites`: SITE-73, SITE-74

## Impact
Sites service (new table, proxy), the app's page in My apps. No change in the agent.
