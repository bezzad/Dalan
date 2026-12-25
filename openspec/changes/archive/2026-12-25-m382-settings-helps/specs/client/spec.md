## MODIFIED Requirements

### Requirement: CLI-207 A control for each kind of setting
An admin setting SHALL have the control of its kind (ADM-19): on/off one switch; an amount a number field with its unit in the page language, for Persian and Latin digits, its range shown only while the entry differs or is wrong; `list` chips to remove and a field to add; `choice` radio cards; `flags` check boxes; an address, an email and a code left to right. A list SHALL be saved in its stored form. No raw `True` or `False` SHALL show, and no help SHALL ask for a raw value.

#### Scenario: A number in Persian
- **GIVEN** the page is Persian and "Access log kept for" is 180 days
- **WHEN** the row shows and the admin types ۲۰۰
- **THEN** the field had ۱۸۰ with «روز» beside it, the range is now under it, and `200` is saved

#### Scenario: Chips
- **GIVEN** the words `DELETE,حذف`
- **WHEN** the admin adds "remove", removes "DELETE" and saves
- **THEN** `حذف,remove` is sent

#### Scenario: Help in plain words
- **WHEN** the tests read the help of every setting in both languages
- **THEN** none says to separate with a comma, names a stored value that its control shows in words, or holds an internal code such as `access_denied`
