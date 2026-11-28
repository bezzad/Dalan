## ADDED Requirements

### Requirement: ADM-23 Page views without personal data
`POST /api/views` with `{"path"}` SHALL need no session, answer 204 and add one view to today's row (day, path) of `admin.page_views`; today is the date in `Admin:StatsTimeZone` (start `Asia/Tehran`). The path is made lower case and SHALL start with `/`, have at most `Admin:PagePathMaxLength` (start 100) characters of `a-z 0-9 / @ . _ : -`; else 400 `bad_path`. Past `Admin:PagePathsPerDay` (start 500) paths in a day, a new path counts as `/other`.

#### Scenario: Three views
- **WHEN** one caller sends `/` and `/Guide`, and another sends `/`
- **THEN** today's page views are `/` 2 and `/guide` 1

#### Scenario: A bad path
- **WHEN** a caller sends `guide` or a path of 101 characters
- **THEN** the answer is 400 `bad_path` and nothing is counted

#### Scenario: Too many paths in a day
- **GIVEN** `PagePathsPerDay` is 2 and today has `/` and `/guide`
- **WHEN** a caller sends `/faq`
- **THEN** `/other` gets one view and `/faq` has no row

### Requirement: ADM-24 Daily visitors without personal data
The first view (ADM-23) of the day from a client address SHALL add one to `visitors` of the day in `admin.site_days`. The server SHALL know a seen address only by a keyed hash whose random key lives in memory and is new each day. No address, hash, cookie or user id SHALL be stored for a view, and a view is not in the access log: the call does not know its caller.

#### Scenario: Two people
- **WHEN** address A sends three views and address B one
- **THEN** today has 2 visitors

#### Scenario: Nothing personal is kept
- **WHEN** a signed-in user sends a view
- **THEN** `admin.page_views` and `admin.site_days` have only days, paths and numbers, and the access log has no new row

#### Scenario: A new day
- **WHEN** address A sends a view today and again after midnight in Tehran
- **THEN** each of the two days has 1 visitor

### Requirement: ADM-25 Site statistics for the admin
`GET /api/admin/stats?days=N` (1 to `Admin:StatsMaxDays`, start 365; default 30; else 400 `bad_days`) SHALL need an admin (ADM-05) and give `time_zone`, `today`, `days`, `totals` and `top_pages`. `days`: each of the last N days, today last, with `views`, `visitors`, and the `users`, `bots`, `sites` and `demos` made that day, which each service counts through its contract. `totals`: the same for all time. `top_pages`: at most `Admin:StatsTopPages` (start 20) paths of the range, most views first.

#### Scenario: A week
- **GIVEN** a user made today and one made 3 days ago, a bot and a demo made today, and three views today
- **WHEN** the admin asks for `days=7`
- **THEN** `days` has 7 entries with today last; today has users 1, bots 1, demos 1, views 3; 3 days ago has users 1; `totals.users` counts every user

#### Scenario: Tehran's day
- **GIVEN** a user made at 2026-11-27T21:00Z
- **WHEN** the admin asks for the stats
- **THEN** the user counts on 2026-11-28 (00:30 in Tehran)

#### Scenario: Wrong range or not an admin
- **WHEN** the admin asks for `days=0`, or a common user asks for `/api/admin/stats`
- **THEN** the answer is 400 `bad_days`, or 403 `not_admin`
