## ADDED Requirements

### Requirement: SITE-63 The owner's devices on the site's own address
On a site in mode `passkey`, `GET /.dalan/passkey/devices` SHALL list, only for the owner's passkey session on that
site and with no-store, each passkey of the owner as `id`, `name`, `created_at`, `last_used_at` and `current` (this
session's), never a key or credential. `POST /.dalan/passkey/revoke` `{"id"}` (SITE-34) SHALL remove one other passkey
of the owner's and audit `site.passkey.revoke`; this session's own gets 409 `this_device`.

#### Scenario: The list
- **GIVEN** the owner has passkeys on the phone and the desktop
- **WHEN** the phone's browser asks `GET /.dalan/passkey/devices`
- **THEN** both are listed by name, the phone's with `"current":true`, and no key or credential is in the answer

#### Scenario: Not the owner's session
- **WHEN** a browser with no passkey session asks for the list or posts a revoke
- **THEN** the answer is 401 `passkey_required`

#### Scenario: Revoke
- **WHEN** the phone revokes the desktop's passkey
- **THEN** it is gone, the desktop's session ends, and the audit log has `site.passkey.revoke`
- **WHEN** the phone revokes its own passkey or one that is not the owner's
- **THEN** the answer is 409 `this_device` or 404 `passkey_not_found`, and nothing is removed
