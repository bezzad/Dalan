# m356: see webhooks and send them again

Status: plan only

## Why
A builder who gets webhooks on a site cannot see what came in. The traffic list (SITE-27) keeps only the method, the path
without its query and the status. The owner approved an inspector with replay for Layer 2 (2026-11-16, docs/DESIGN.md
section 11). The landing page lists it as "Soon".

## What Changes
- The owner of a site can turn on the inspector for it. Then the last requests keep their query, headers, body and answer.
- The owner can send a kept request to the home computer again.
- Off at the start, because the content can hold private data. In memory only, like SITE-27.

New settings (starting values for review): `Sites:InspectorEnabled` (true), `Sites:InspectorRequests` (20 per site),
`Sites:InspectorBodyKb` (64 per body), `Sites:InspectorHours` (24).

## Capabilities
### Modified Capabilities
- `sites`: SITE-68, SITE-69

## Impact
Sites service (traffic, proxy), the app's page in My apps. No change in the agent.
