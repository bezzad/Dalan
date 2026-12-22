# m357: password and IP allowlist in front of a site

Status: plan only

## Why
A builder wants to show a site only to some people, or only to a company's fixed addresses. The owner approved Basic Auth
and an IP allowlist for Layer 2 (2026-11-16, docs/DESIGN.md section 11). The landing page lists it as "Soon".

## What Changes
- The owner of a site can set a user name and a password. Dalan asks for them before a request goes to the home computer.
- The owner can set a list of allowed addresses and ranges.
- With both, a visitor needs both. The login modes (SITE-26, SITE-29) stay as they are and come after them.

New settings (starting values for review): `Sites:PasswordTriesPerMinute` (10 per address), `Sites:AllowedRangesPerSite` (50).

## Capabilities
### Modified Capabilities
- `sites`: SITE-70, SITE-71

## Impact
Sites service (site row, proxy), the app's page in My apps. No change in the agent.
