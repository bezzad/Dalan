# Tasks

**Deferred for a later milestone.** Start after the owner asks to apply this change and the install and publish flows are ready.

## 1. Resume inside Dalan

- [ ] 1.1 Write failing ONB-01 tests, then derive pending setup from the first site publish state using the app owner account. Verify a real pending step, a completed step and a page visit alone.
- [ ] 1.2 Write failing ONB-01 UI tests, then add dashboard resume and guide actions. Verify the exact app step, ownership checks and the action disappearing after completion in Persian RTL and English LTR.

## 2. Optional email follow-up

- [ ] 2.1 Write failing ONB-02 eligibility tests, then add the owner preference, off-by-default setting and reminder scheduling. Verify the delay, verified-email requirement, completion and opt-out before send.
- [ ] 2.2 Write failing ONB-02 delivery tests, then add the official Dalan email, authorized resume link and unsubscribe. Verify at most one reminder across retries or restarts, expiry and cleanup of reminder jobs.
- [ ] 2.3 Verify the complete path from unfinished setup through dashboard or email resume and check that disabled follow-up leaves support and setup usable.

## Workflow follow-up

- Keep this change open until approved for implementation. Archive after the milestone is accepted.
