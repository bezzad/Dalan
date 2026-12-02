## 1. Agent
- [x] 1.1 Failing tests: first start copies itself and writes `current`; a crash restarts with 1, 2, 4 s; a long run resets the wait; a clean exit ends; a stop stops the agent (AGT-25)
- [x] 1.2 `Launcher` class, `dalan run`, `dalan start` as the launcher, Windows `taskkill /T` and text

## 2. Docs and gate
- [x] 2.1 m100: AGT-25 out (now here), rollback as AGT-30 in task 2.2; help text; docs/ARCHITECTURE decision
- [ ] 2.2 CI green on GitHub; review the whole diff; merge; archive m107
- [ ] 2.3 A release run builds the agent for every system (DEL-10)
