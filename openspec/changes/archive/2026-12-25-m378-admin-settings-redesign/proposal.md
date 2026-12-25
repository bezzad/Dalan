## Why

`/dashboard/admin/settings` is one long page with all 223 settings by service. It shows code names, an on/off setting is a select with Save and Default, units are English only, and "Changed" shows for a value that equals its start value. The owner wants it tidy and easy, on a phone first (2026-12-25).

## What Changes

- The page opens with a list of topics; a topic has its own address and small titled groups, rare limits in a folded "Advanced" (CLI-83).
- Each kind of setting has its own control: a switch, a number with its unit, chips, choices, a text (CLI-207).
- A switch saves at once; Save and Cancel show only for a value that differs; "Back to default" only for a changed one; a risky change asks with both values in words (CLI-208).
- The code key is no longer on the page; the search still finds it (CLI-83).
- The server says which control a setting has, sends a switch as `true` or `false`, and says "changed" only for a value that truly differs (ADM-06, ADM-19).

Names, help texts, values, keys, ranges and the server's checks stay as they are.

**The false "Changed":** `changed` was true when a stored row existed, whatever its value. .NET reads JSON `true` as the text `True`, and the panel stores `true`, so a comparison of texts would be wrong too.

## Capabilities

### New Capabilities

### Modified Capabilities

- `client`: the admin settings page (CLI-25, CLI-83, CLI-207, CLI-208).
- `admin`: the settings list and its descriptions (ADM-06, ADM-19).

## Impact

`client/src` (the settings page, topics, shared controls), `settings.json` and the catalog of `Dalan.Admin`, the test server's fixture. No migration and no new setting.
