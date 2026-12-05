# Tasks

## 1. Conversation storage and account access

- [x] 1.1 Write failing tests for SUP-01, ADM-17 and ADM-18, then add conversation storage and the legacy migration. Check that existing messages and read state survive, old links still open, different topics get different IDs, and a forged account or conversation ID cannot expose or alter history.
- [x] 1.2 Write failing tests for SUP-03, then implement the verified-email claim through Identity. Check automatic recovery on another device, claim after adding email to a phone account, preservation of resolved history, concurrent claims, and rejection of a mismatched account on a shared browser.

## 2. Guest verification

- [ ] 2.1 Write failing SUP-02 tests for challenge replay, expiry and request limits, then add the Dalan-served image and audio challenge. Verify challenge issue and send limits at the API and registration of the settings in the admin catalog.
- [ ] 2.2 Write failing SUP-02 and ADM-34 tests, then add the pending message, mail job, link exchange and guest session. Check SMTP failure and recovery, expiry and resend, harmless link preview, scope to one conversation, and exactly one admin notice after proof.

## 3. Admin replies and delivery

- [ ] 3.1 Write failing ADM-18, ADM-34 and CLI-177 tests, then add the admin list, latest-message preview, unread state, chronological conversation view and reply composer. Check the user link, legacy read audit, guest label, admin-only access, and exact conversation link from the bell. Update the admin routes in `docs/PAGES.md`.
- [ ] 3.2 Write failing SUP-04 tests, then dispatch the reply copy, site notice and optional push through Notification. Check the configured Dalan sender, verified recipients, exact links, failed delivery, and retry without another reply or bell item. Verify that support sends no SMS and unrelated notice types keep their own delivery policy.

## 4. Support bubble and help

- [ ] 4.1 Write failing SUP-05 and CLI-57 UI tests, then build the bubble, panel and the shared Contact us entry. Check that a guest can start from sign-in, a signed-in user can start from install or dashboard, and a user can open history or start a separate topic. Update `docs/PAGES.md` and document reused variants in `docs/UI.md`.
- [ ] 4.2 Write failing SUP-05 tests, then use the FAQ and guides for local suggestions. Check app context review, matched and unmatched questions, preserved draft text and a visible contact action in both languages.
- [ ] 4.3 Exercise the guest and signed-in exchanges from start to admin reply, including the bell links and return to history after sign-in. Run the required rule checks and review the PR's UI captures in Persian RTL, English LTR, both themes and narrow viewports.

## Workflow follow-up

- Apply after the owner reviews this proposal. Review the CI and UI evidence, then archive after the milestone is accepted.
