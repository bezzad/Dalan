# Support conversations

## Why

Today the contact form stores a single message and the admin Reply button opens personal mail. A developer who needs help getting an app online needs a place to continue the exchange and find it later.

## What Changes

- Give each topic its own conversation. Put the support bubble on the install, dashboard and sign-in screens. Keep Contact us in the footer and connect it to the same service.
- Suggest answers from the FAQ and guides in the bubble. Let users carry their question into a message at any point.
- Use the signed-in user ID. Give visitors access by verified email and add their history automatically to an account with the same verified email.
- Let admins open a conversation from the inbox or bell and reply on behalf of Dalan. Users get a site notice, push when enabled, and a reply copy at their verified email.

## Capabilities

### New Capabilities

- `support` owns support conversations, visitor access, replies, the bubble and help suggestions.

### Modified Capabilities

- `admin` adapts contact submission, the admin list and its bell links.
- `client` keeps the contact entry and account link in the new conversation views.

## Impact

Admin contact records and access logs, Identity's verified-email lookup, Notification's SMTP, inbox and push, and the PWA. Existing contact messages and bell links stay reachable. Future reminders are tracked in the separate [onboarding follow-up change](https://github.com/bezzad/Dalan/tree/codex/support-openspec/openspec/changes/m142-onboarding-follow-up).
