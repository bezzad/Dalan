## 1. Server
- [x] 1.1 Failing tests: a report is saved with six fields only; a bad field is refused; `blocked` tells the owner; the overview rates; the halt and the restart (ADM-30, ADM-31)
- [x] 1.2 `sites.agent_reports` and `sites.agent_halts`; `POST /api/agent/reports`; the admin doors; the halt in SITE-43
- [x] 1.3 Failing test, then the overview card in the client (CLI-158)

## 2. Agent
- [x] 2.1 Failing tests: the launcher leaves `success`, `rollback` and `blocked`; `dalan run` posts them; a bad download posts `failure`; `dalan status` warns (AGT-27, AGT-28)
- [x] 2.2 `UpdateReports`, the launcher's notes, the status warning

## 3. Gate
- [x] 3.1 m100: AGT-27, AGT-28, ADM-30, ADM-31 out (now here), tasks 2.2b and 2.3 name m113
- [x] 3.2 CI green on GitHub; review the whole diff; merge; archive m113
