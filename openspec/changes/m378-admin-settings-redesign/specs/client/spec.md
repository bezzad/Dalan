## MODIFIED Requirements

### Requirement: CLI-25 Admin screen
The admin screen SHALL have pages: settings (by topic, CLI-83), users (search; approve or refuse a builder request; suspend or unsuspend; open the user's access log), builder requests, bots (search; suspend or unsuspend; open the bot's access log), access log (search by user, bot, phone or address; times shown in UTC and local time) and audit log. A value is checked by its kind before it is sent.

#### Scenario: Settings grouped and checked
- **GIVEN** settings `Relay:MaxTextLength` (number) and `Admin:PageSize` (number)
- **WHEN** the settings page is drawn and the admin types `abc` for a number
- **THEN** they are in the topics "Bots and messages" and "Website and admin panel", and Save is off for `abc`

#### Scenario: Suspended bot in a chat
- **WHEN** a user writes to a suspended bot
- **THEN** the chat shows that the bot is suspended

### Requirement: CLI-83 Readable admin settings
The admin settings page SHALL open with a list of topics by what the admin wants to do, each with an icon, one line and its number of changed settings. A topic SHALL open at `/dashboard/admin/settings/<topic>` with Back and show its settings in titled groups, the rare ones in a folded "Advanced" at the end. Every described setting SHALL be in exactly one topic. The search SHALL look in every topic by name, help and key, and name the topic of each result; "Changed only" SHALL show the changed ones. A row SHALL have its name and help in the page language and "Needs restart"; the key SHALL NOT show.

#### Scenario: Every setting has one place
- **WHEN** the tests compare the topics with the described settings
- **THEN** each setting is in exactly one group of one topic; a new one with no topic fails the test by its key

#### Scenario: Readable row
- **WHEN** the admin opens "Files, data and backup" in English
- **THEN** the address is `/dashboard/admin/settings/data`, `AccessLogRetentionDays` shows as "Access log kept for" with "days" and its help and no key, and Back opens the list

#### Scenario: Changed and restart
- **GIVEN** a setting whose value differs from its start value, and one that applies only after a restart
- **WHEN** the settings page shows them
- **THEN** the first has its default in words and "Back to default" (CLI-208), its topic says "1 changed", and the second has "Needs restart"

#### Scenario: Risky
- **WHEN** the admin changes the Bot API address and presses Save
- **THEN** a question shows the old and the new value, and nothing saves until the admin confirms

#### Scenario: Search
- **WHEN** the admin types "log", or `AccessLogRetentionDays`, in the search box
- **THEN** only settings whose name, help or key has it show, under the names of their topics, and no key is on the page

#### Scenario: A setting with no topic
- **GIVEN** the server lists a setting this client does not know
- **WHEN** the settings page opens
- **THEN** it is in "Other settings", the last topic

## ADDED Requirements

### Requirement: CLI-207 A control for each kind of setting
An admin setting SHALL have the control of its kind (ADM-19): on/off one switch; an amount a number field with its unit in the page language, for Persian and Latin digits, its range shown only while the entry differs or is wrong; `list` chips to remove and a field to add; `choice` radio cards; `flags` check boxes; an address, an email and a code left to right. A list SHALL be saved in its stored form. No raw `True` or `False` SHALL show.

#### Scenario: A number in Persian
- **GIVEN** the page is Persian and "Access log kept for" is 180 days
- **WHEN** the row shows and the admin types ۲۰۰
- **THEN** the field had ۱۸۰ with «روز» beside it, the range is now under it, and `200` is saved

#### Scenario: Chips
- **GIVEN** the words `DELETE,حذف`
- **WHEN** the admin adds "remove", removes "DELETE" and saves
- **THEN** `حذف,remove` is sent

### Requirement: CLI-208 Save, default and risky settings
A switch and a radio card SHALL save at once with a toast and go back if the save fails. For the other kinds Save and Cancel SHALL show only while the entry differs from the saved value; Enter SHALL save; Save SHALL be off for a wrong entry. A changed setting SHALL show its default in words and a small "Back to default" button. Before a risky setting is saved or put back, a question SHALL show its name with the old and the new value in words; "Cancel" SHALL leave the saved value.

#### Scenario: A switch that fails
- **WHEN** the admin turns a switch on and the server answers an error
- **THEN** an error toast shows and the switch is off again

#### Scenario: A risky switch
- **WHEN** the admin turns "Own domains for sites" off
- **THEN** a question says from On to Off, nothing is sent before the answer, and Cancel leaves it on

#### Scenario: Not changed
- **WHEN** a setting has its default value
- **THEN** its row has no default line, no "Back to default", no Save and no Cancel
