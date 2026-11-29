# m78: Server move status

## Why
The new server builds main after the owner adds its GitHub key; nobody could see from GitHub whether it is ready.

## What changes
- OPS-24: step `status` of `server-move` shows the new server's release, the end of its build log and `/health`. No new setting.
