# m358: webhook signatures checked before they reach you

Status: plan only

**Waits for the owner's decision.** The landing page lists this item as "Soon", but no approval of the feature was found in
docs/DESIGN.md. Do not start before the owner says yes. If the owner says no, the landing item goes and this plan is deleted.

## Why
A webhook address is public, so anyone can send a false webhook to it. Many senders sign each webhook with a shared secret.
Dalan could check it and pass only the real ones to the home computer.

## What Changes
- The owner of a site can add a check to a path: the header with the signature, the secret and the form of the signature.
- A request to that path with a wrong or missing signature stops at Dalan.
- First form: HMAC-SHA256 of the raw body, in hex or base64, with an optional prefix such as `sha256=`.

To decide: is it worth it, since the app can check the signature itself, and Dalan must keep the secret in a form it can
read? New setting (starting value for review): `Sites:SignatureChecksPerSite` (5).

## Capabilities
### Modified Capabilities
- `sites`: SITE-72

## Impact
Sites service (new table, proxy), the app's page in My apps. No change in the agent.
