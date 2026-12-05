# m145: an update also updates the `dalan` file the user types

## Why
Owner (2026-12-05): `dalan update` downloaded 2.9.0 again and again while 2.9.0 already ran. The `dalan` on the PATH was
still the first copy, 1.116.0: an update fills only the versions folder, so that old file never learned AGT-32. `claude update`
says "up to date"; Dalan should too.

## What changes
- AGT-33: `dalan update`, the launcher's start and each healthy switch to an automatic update (AGT-30) replace the `dalan`
  file outside the versions folder with the version `current` names, when that file is older. The swap is atomic (copy next to
  it, then rename); on Windows the running file is first renamed to `.old`. A failure (no write right) prints one line and
  changes nothing else.

## Not changing
- No new setting.
