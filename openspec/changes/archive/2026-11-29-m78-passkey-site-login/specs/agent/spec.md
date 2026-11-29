## ADDED Requirements

### Requirement: AGT-19 Passkeys from the command line
`dalan passkey link [<site>]` SHALL print a one-time link (SITE-31). `dalan passkey reset [<site>]` SHALL remove all the owner's passkeys (SITE-33) and print a new link. `dalan passkey list` SHALL print the passkeys. `dalan passkey on <site> [--fresh /a,/b]` SHALL set the site to mode `passkey` with those fresh paths, and `dalan passkey off <site>` to mode `off`. Each needs the saved key.

#### Scenario: Link and reset
- **GIVEN** a logged-in agent whose builder owns `vault`
- **WHEN** they run `dalan passkey on vault --fresh /admin`, then `dalan passkey link`, then `dalan passkey reset`
- **THEN** `vault` is in mode `passkey` with fresh path `/admin`, each link command prints a link of `vault`, and after reset the owner has no passkey
