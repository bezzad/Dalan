# Onboarding follow-up

**Deferred.** Keep this change open for a later owner review. The support milestone can ship first.

## Why

A developer may create an app and leave before it is online. Dalan can help them return to the exact step where they stopped.

## What Changes

- Use the signed-in account and real setup progress to recognize an unfinished step, such as a created site that has never been published.
- Show a resume action and a guide in the dashboard.
- Later, send one Dalan reminder per unfinished step to an opted-in account with a verified email. Link to the exact step and cancel the reminder when the step is complete.

## Capabilities

### New Capabilities

- `onboarding` owns unfinished setup, resume links and reminder eligibility.

### Modified Capabilities

## Impact

The dashboard, the existing app setup and publish state, account preferences and Notification email. This does not ship with the support widget.
