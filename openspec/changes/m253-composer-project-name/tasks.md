## 1. Message box names the project (CON-220)
- [x] 1.1 Browser test: a project's main chat has "Message to ArcaneBot project…" in both languages; Models says "Main chat defaults"
- [x] 1.2 `chatBar()` uses `projectPh` with the project's name between FSI and PDI; every "parent session" text replaced in both languages

## 2. Copy only on code (CON-221)
- [x] 2.1 Browser test at 390 and 320, fa and en, light and dark: one Copy, inside the code block; no `.msg-acts`; the compact line has the database icon and no button
- [x] 2.2 Remove `msgActs()` and its CSS; the compact line uses `icon("database")`
- [x] 2.3 docs/CONSOLE-UI.md
