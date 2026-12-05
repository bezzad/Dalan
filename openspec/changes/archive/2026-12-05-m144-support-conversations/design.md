# Design

## Context

`Admin/Contact` already saves the session user ID, contact email, text and trusted connection address. `ContactNotice` sends the admin to the inbox list. `client/src/admin.ts` currently opens a mail app. Identity already exposes a verified-email lookup. Notification provides SMTP, inbox and push contracts.

## Goals / Non-Goals

**Goals:** Use one support service for the footer and bubble. Keep the whole history on Dalan. Make admin replies and notification links open the right conversation.

**Non-Goals:** Incoming email replies, SMS for support notices, automated answers, and activity reminders. The latter have their own deferred change.

## Decisions

1. Keep support records with Admin. Give each conversation an ID, optional account owner, verified guest contact, subject and state. Store chronological messages, which side sent them and unread state. Keep the staff actor internally. Use stable IDs for legacy routing. Represent each old contact row once and preserve its sender, date and read state. A legacy guest address is unproven until verified. Offer a verification link before emailing reply text to such an address. Never join legacy records by a typed address alone.
2. Use session identity for account senders. Use Identity's address normalization and verified-email contract for the automatic claim. Trigger it on the first support read after sign-in and after email verification. Claim only verified, unowned rows in an atomic update. Keep one history even if devices claim at the same time. For phone-only accounts, ask for a reply email and use the existing account verification flow. Keep in-site access while verification is pending.
3. Render a local, accessible image challenge with a same-origin audio option. Use short-lived one-use proofs and limit issue, submit and resend using the host's trusted client address and recipient limits. Exchange a verified email token for a revocable conversation-scoped HttpOnly, Secure cookie using Dalan's session protections. Keep text and tokens out of local storage and logs. A token in a URL is removed after exchange. Avoid consuming tokens on an email scanner's GET. Record verification email sends through the existing access log.
4. Save the message and notification work in one database transaction. Dispatch after commit, using one job per message, channel and recipient. Reuse Notification contracts, extend them for support email and push without SMS, and preserve other callers' delivery policies. Use the existing SMTP setup with a configurable support sender and Dalan Support display name. Check verified destinations at delivery time. A signed-in recipient uses an account route after sign-in. A verified guest receives a scoped return link. The inbox bell link for admins opens the exact conversation.
5. The bubble uses an icon and the label Support with no automatic pop-up. Use the documented button, panel and message composer styles. On narrow screens the panel opens above navigation and the safe area. Reuse the existing FAQ and guides in both languages. Offer local keyword and page matches, a short next step, and an action to read the guide. Keep Contact support visible and preserve the typed question. Make the install name and error code visible in the draft before sending.
6. Verify in Persian RTL and English LTR, light and dark themes, and on narrow screens. Capture the production variants in the Development gallery and review the PR's UI evidence before merge.

## Settings

Reuse the existing ContactMaxLength, ContactPerAddressPerDay, ContactNoticeLength, PageSize, host IP limits, site origin, and SMTP settings. Register the following new settings in the admin catalog. Starting values below are proposals where the project has no default for the same purpose.

| Setting | Starting value |
| --- | --- |
| `Admin:SupportSubjectMaxLength` | 120 characters |
| `Admin:SupportChallengeDigits` | 6 |
| `Admin:SupportChallengeMinutes` | 2 |
| `Admin:SupportChallengeAttempts` | 5 |
| `Admin:SupportChallengePerAddressPerDay` | 100 |
| `Admin:SupportVerifyLinkMinutes` | 30 |
| `Admin:SupportGuestSessionDays` | 7 |
| `Admin:SupportPendingDays` | 7 |
| `Admin:SupportVerifyPerRecipientPerDay` | 5 |
| `Admin:SupportVerifyPerAddressPerDay` | 20 |
| `Admin:SupportRepliesPerTopicPerDay` | 50 messages |
| `Admin:SupportMailRetrySeconds` | 60 seconds |
| `Notification:SupportFromAddress` | `support@dalanet.ir` subject to SMTP sender setup |

## Risks / Trade-offs

The app and the challenge can run with only Dalan reachable. If SMTP is temporarily down, keep the visitor's first message pending and retry verification mail within its expiry and limits. Signed-in support still works. Provider retries must never create another chat message or bell notice. The admin view keeps legacy messages reachable during the transition.
