## ADDED Requirements

### Requirement: ADM-26 Start funnel for the admin
`GET /api/admin/funnel?days=N` (N as in ADM-25, else 400 `bad_days`) SHALL need an admin and give `steps`, each `{"step", "users"}`, for the users who joined in the last N days: `joined`, `phone` (has a verified phone, which is enough to build with `Identity:AutoBuilder`), `made` (owns a bot, site or demo), `connected` (a bot of theirs polled, or their agent opened a site or demo), `used` (another person chatted with their bot). Each service answers for its own data through its contract.

#### Scenario: Counts
- **GIVEN** three new users: one with only an email, one with a phone who made a bot that never polled, and one with a phone whose bot polled and has a chat with another person
- **WHEN** the admin asks for the funnel of 7 days
- **THEN** the steps are joined 3, phone 2, made 2, connected 1, used 1

#### Scenario: Old users are not in it
- **GIVEN** a user who joined 40 days ago
- **WHEN** the admin asks for 30 days
- **THEN** that user is in no step

### Requirement: ADM-27 Users stuck at a step
`GET /api/admin/funnel?days=N&step=S` SHALL also give `stuck`: the users of the range who reached step S but not the next one, newest first, at most `Admin:PageSize`, each as in ADM-11. An unknown step or `used` (the last) SHALL get 400 `bad_step`.

#### Scenario: Stuck after making
- **GIVEN** the users of ADM-26's first scenario
- **WHEN** the admin asks for `step=made`
- **THEN** `stuck` is the user whose bot never polled
