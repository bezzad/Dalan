# Tasks

Owner asked 2026-11-28 (thread "Fix account merge and complete sign-up"). Next milestones of the same thread:
m59 account fields and verification (names, national id, verified phone and email, email link, verified phone for
sites, national-id check hook), m60 complete sign-up, m61 Google login behind settings.

- [x] 1. Tests: AUTH-46 (Identity MergeTests, SecondFactorTests), REL-55 renamed, CLI-70 client texts
- [x] 2. Server: no product refusal; Identity moves keys and OAuth apps; Sites moves sites and demos on `UserMerged`
- [x] 3. Client: refusal texts removed, merge note changed in both languages
- [x] 4. CI green, final review, merge (#159), deploy, archive
