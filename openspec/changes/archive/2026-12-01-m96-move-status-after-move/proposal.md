# m96: server-move status and finish after the move

## Why
GitHub run 46620141169 (2026-12-01): `server-move` with step `status` and the live server's address failed with
"DEPLOY_HOST is already the new server: the move is done". After a move `DEPLOY_HOST` is the new server, so the owner
could no longer use `status` to see its build, though `status` and `finish` touch only the new server.

## What changes
- OPS-24: the "move is done" stop applies to `prepare`, `cutover`, `install` and `dns` only; `status` and `finish`
  run when `DEPLOY_HOST` is already the new server.
- `.github/workflows/server-move.yml`, `tests/deploy/server_move_test.sh`. No new setting.
