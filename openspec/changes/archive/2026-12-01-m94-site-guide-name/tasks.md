# Tasks

Owner reported 2026-12-01 ("in /guide/site no place to create new web app, just we can select exist one"); plan OK-ed
the same day. Failing test with the rule ID first; CI on GitHub (rule 11).

- [x] 1. Browser tests: a builder with no site gets the default name; a builder with a site gets an empty field, types a new name or chooses one, and only that site is followed (CLI-146, CLI-111)
- [x] 2. Client: step 3 of `siteFlow`, texts in both languages
- [x] 3. CI green, final review, merge (PR 228), archive
