## ADDED Requirements

### Requirement: REL-59 The admin hears of each new bot
Any builder MAY make a bot (REL-36, REL-46). Each new bot SHALL add a notice (NTF-12) for every admin, which is pushed at once (NTF-13): the bot's `@username`, its name, the builder's name and id, and a link to the bot's admin page `/dashboard/admin/bots/{id}`, so the admin can check it and suspend the bot or the user (owner, 2026-11-28: bad content can get the site filtered). A refused create SHALL NOT add a notice. A failed notice SHALL NOT fail the create.

#### Scenario: New bot
- **WHEN** user 7 makes bot `weather_bot` "Weather"
- **THEN** each admin's inbox has a notice with `@weather_bot`, "Weather", user 7's name and id, and the link `/dashboard/admin/bots/<id>`, and each admin's push device gets it

#### Scenario: Refused
- **WHEN** a create is refused (bad username, username taken, bot limit)
- **THEN** no notice is added
