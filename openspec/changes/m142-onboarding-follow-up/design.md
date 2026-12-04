# Design

## Context

Dalan already knows the account that owns an app and can inspect setup and publish state through the existing service contracts. A visitor's page dwell time says little about whether they need help.

## Goals / Non-Goals

**Goals:** Link owners to a real unfinished step. If they opt in, send a timely email with the same route and guide.

**Non-Goals:** Third-party analytics, cross-site identity, guest tracking, and a marketing campaign system.

## Decisions

- Start with a site that has been created and never published. Derive a stable step occurrence from the app's first-party state. Store only the account, app, step key, timestamp and reminder outcome needed for this feature.
- Show a resume action and guide in the dashboard before enabling email. Reuse the existing authenticated app route and check ownership on open.
- In the email stage, use the existing account preferences and SMTP contracts. Check opt-in, owner, verified email and current step before delivery. Record one outcome per app and step occurrence. Cancel pending jobs on completion or opt-out. Make unsubscribe work from the email.
- Keep this change deferred until the actual install and publish flows are ready and the owner asks to apply it.

## Settings

| Setting | Proposed starting value |
| --- | --- |
| `Notification:SetupReminderEnabled` | Off |
| `Notification:SetupReminderDelayHours` | 24 hours |
| `Notification:SetupReminderValidityDays` | 7 days |
| `Notification:SetupReminderRecordDays` | 30 days |

Reuse the site origin and the configured Dalan mail sender. Keep the per-account preference off until enabled by the account owner. The step occurrence and sent marker must still prevent repeat mail if old job records are cleaned up.

## Risks / Trade-offs

A stale setup state can send unwanted email. Recheck it before sending, suppress repeat mail, and let an account opt out. Product help and the support conversation continue to work if follow-up is off.
