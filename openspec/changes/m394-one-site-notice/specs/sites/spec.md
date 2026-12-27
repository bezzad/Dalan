## MODIFIED Requirements

### Requirement: SITE-25 The admin hears of each new site
Any builder MAY make a permanent site (owner, 2026-11-27: for now, with no approval). Each new site name, by a first claim (SITE-03) or a reserve (SITE-24), and each new demo link (SITE-18) SHALL add a notice (NTF-12) for every admin: the site or demo address, the builder's name and id, and a link to the builder's admin page (CLI-93), so the admin can check it and delete the site or suspend the user (owner, 2026-11-28: demos too). A reconnect to an own name or a live demo SHALL NOT. A builder SHALL give at most one notice for a site name, ever: also after the site is deleted and made again, after a server restart, and for claims at the same moment (owner, 2026-12-27). The same name made later by another builder SHALL give a notice again.

#### Scenario: Reserve
- **WHEN** user 7 reserves `shop`
- **THEN** each admin's inbox has a notice with `shop.<sites domain>`, user 7's name and the link `/dashboard/admin/users/7`

#### Scenario: Same name again
- **WHEN** user 7's agent connects again with `shop`
- **THEN** no new notice is added

#### Scenario: New demo
- **WHEN** user 7's agent opens a new demo
- **THEN** each admin's inbox has a notice with `<demo host>/<id>/`, user 7's name and the link `/dashboard/admin/users/7`; opening the same live demo again adds none

#### Scenario: Deleted and made again
- **GIVEN** user 7 made `shop` and then deleted it
- **WHEN** user 7's agent connects with `shop` again, also after a server restart
- **THEN** the site is made and no new notice is added

#### Scenario: Another builder takes the name
- **GIVEN** user 7 deleted `shop`
- **WHEN** user 8 reserves `shop`
- **THEN** each admin's inbox has one new notice with user 8's name

#### Scenario: Two claims at once
- **WHEN** two claims of `shop` by user 7 arrive at the same moment
- **THEN** each admin's inbox has one notice

#### Scenario: Sites made before
- **GIVEN** user 7 had `shop` before this rule
- **WHEN** they delete it and make it again
- **THEN** no notice is added
