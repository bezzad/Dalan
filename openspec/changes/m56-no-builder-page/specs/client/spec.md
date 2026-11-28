## ADDED Requirements

### Requirement: CLI-118 One Requests page for the admin
The admin Requests page SHALL show everything that waits for the admin: first the showcase requests (ADM-13, CLI-29) with Approve and Refuse, or "No new showcase requests"; then, only when there is at least one, the builder requests (AUTH-19), which come only while `Identity:AutoBuilder` is off. There SHALL be no separate Showcase page in the admin menu; `/dashboard/admin/showcase` SHALL open Requests for an admin. The overview's Sites card SHALL not be a link, since sites have no admin page.

#### Scenario: No builder requests
- **GIVEN** `Identity:AutoBuilder` is on and one bot asks for the showcase
- **WHEN** the admin opens Requests
- **THEN** it shows that showcase request and no builder part

#### Scenario: Builder requests
- **GIVEN** `Identity:AutoBuilder` is off and a user asked to build
- **WHEN** the admin opens Requests
- **THEN** it shows the showcase part, then "Builder requests" with that user and Approve and Refuse

#### Scenario: Old address
- **WHEN** an admin opens `/dashboard/admin/showcase`
- **THEN** the address becomes `/dashboard/admin/requests`

## MODIFIED Requirements

### Requirement: CLI-23 Builder request in the account screen
A user with a verified phone SHALL be a builder with no request (AUTH-39): no "become a builder" button and no "waiting for approval". There SHALL be no Builder page (owner, 2026-11-28). A user who cannot build yet SHALL see the next step on My bots and on My apps: with no phone, a note that building needs a verified mobile number, with a button that opens Profile to verify it (CLI-34); refused by the admin, the refused note; not yet approved while `Identity:AutoBuilder` is off, the closed note. For a builder My bots and My apps SHALL show the bots and the apps.

#### Scenario: What the account screen shows
- **GIVEN** a user with no phone
- **WHEN** the dashboard opens
- **THEN** there is no Builder page; My bots and My apps are in the menu

#### Scenario: No phone
- **GIVEN** a user with no phone
- **WHEN** My bots or My apps opens
- **THEN** it says building needs a verified mobile number and has a button that opens Profile, and no request button

#### Scenario: Not a builder opens My bots
- **GIVEN** a user who logged in by email, with no phone and builder state `none`
- **WHEN** the user opens "My bots"
- **THEN** the address is `/dashboard/bots`, the title is "My bots", and the page says to verify the mobile first, with its button

#### Scenario: A verified phone
- **WHEN** a user with a verified phone opens My bots
- **THEN** it shows their bots or the empty state with "New bot", and no request button

#### Scenario: Refused
- **GIVEN** a user the admin refused
- **WHEN** My bots opens
- **THEN** it shows the refused note and no button

### Requirement: CLI-77 Settings area
The account screen SHALL be a settings area: a side menu and one section per page, each at its own address: `/account/profile`, `/account/security`, `/account/notifications`, `/account/preferences` and `/account/keys` (only an approved builder or an admin). The old `/account/builder` SHALL open My bots (CLI-23). `/account` SHALL open Profile at 760px and wider, and the menu list below. A section page SHALL show a breadcrumb, a title, a description and rows.

#### Scenario: Desktop
- **WHEN** a user opens `/account` in a 1280px wide browser
- **THEN** the side menu shows the Account group, the current item is Profile, and the page shows `Settings › Profile` with the username, phone and email rows

#### Scenario: One address per section
- **WHEN** the user picks "Login and security", then presses Back
- **THEN** the address was `/account/security`, and Back shows Profile again

#### Scenario: A row's button
- **WHEN** a row's value is changed
- **THEN** its button is primary, and plain again when the value is as saved

#### Scenario: Builder group
- **GIVEN** a user who is not an approved builder or an admin
- **WHEN** the settings area opens
- **THEN** there is no Building group, `/account/keys` opens Profile and `/account/builder` opens My bots

#### Scenario: Builder section
- **GIVEN** an approved builder
- **WHEN** the settings area opens
- **THEN** the Building group has only Access keys

#### Scenario: Login methods
- **GIVEN** a user with a password and a phone, no email and no GitHub
- **WHEN** Login and security opens
- **THEN** Password and Phone show "Connected", Email and GitHub show "Not connected" with "Set up" and "Link"

#### Scenario: Preferences
- **WHEN** the user picks "Dark" or "English" in Preferences
- **THEN** the theme or the language applies at once, and that radio card is the chosen one

#### Scenario: Phone
- **WHEN** `/account` opens on a 360px phone
- **THEN** it shows the menu as a list of rows; picking Notifications opens `/account/notifications` with "‹ Settings" at the start

#### Scenario: Quiet buttons
- **WHEN** the Profile page opens
- **THEN** no button on it is primary; after the username is changed, its "Save" is primary

### Requirement: CLI-81 One dashboard for signed-in pages
Every signed-in page except a bot's chat SHALL be in one dashboard frame at `/dashboard/...` with a side menu in groups: Workspace (Chats, My bots and My apps, for every user; CLI-23 says what My bots and My apps show to a user who cannot build yet), Account (the sections of CLI-77), and Admin only for an admin. The old addresses (`/account/*`, `/chats`, `/bots`, `/apps`, `/admin`) SHALL redirect to their new place. An admin page opened by a user who is not an admin SHALL show "Not found".

#### Scenario: Common user
- **GIVEN** a user who is not a builder or an admin
- **WHEN** the dashboard opens
- **THEN** the menu has Workspace with Chats, My bots and My apps, and Account; there is no Building or Admin group

#### Scenario: Admin
- **GIVEN** an admin
- **WHEN** the dashboard opens
- **THEN** the menu also has the Admin group with its nine items: Overview, Requests, Users, Bots, Messages, Settings, Access log, Audit log, Backup

#### Scenario: Typed admin address
- **GIVEN** a user who is not an admin
- **WHEN** the user opens `/dashboard/admin/settings`
- **THEN** the page says "Not found" and shows no admin data

#### Scenario: Old address
- **WHEN** a user opens `/admin` or `/bots`
- **THEN** the address becomes `/dashboard/admin` or `/dashboard/bots`

#### Scenario: The menu takes every click
- **GIVEN** a wide window and a workspace page with a list (My bots with two bots)
- **WHEN** the user moves the pointer over a side menu item and clicks it
- **THEN** the item is the top element there, and its page opens
