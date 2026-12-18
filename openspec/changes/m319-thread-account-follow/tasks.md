## 1. Console
- [x] 1.1 `Threads.cs`: engine-aware account for a new thread and before each start (CON-322, CON-224)
- [x] 1.2 `Threads.ParentSwitched` and `Chat.cs`: a Claude or Codex switch of the main chat moves paused and stopped same-engine threads and queues them to continue (CON-323)
- [x] 1.3 `Threads.TurnEnded`: one line to the main session on a limit, once per pause (CON-324, CON-139)
- [x] 1.4 `/api/threads/control` action `account` and the card's "Switch account and continue" dialog (CON-324)
- [x] 1.5 Tests: test_dalan_console.py, console UI test
- [x] 1.6 docs/CONSOLE.md, docs/CONSOLE-UI.md
