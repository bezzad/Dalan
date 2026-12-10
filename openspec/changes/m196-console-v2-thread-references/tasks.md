# Tasks

One step = one milestone and PR (plain-word title), then its archive. Rule IDs are picked from origin/main when a step
starts. Visual reference: the owner's approved prototype and arrow close-ups; the SVG paths are in `proposal.md`.
Each UI step is checked in Persian and English, phone and desktop, with screenshots.

- [x] 1. m195: audit, decisions and plan
- [x] 2. m195: the orchestration engine (CON-143 to CON-147): tasks with priority and prerequisites, the queue and
      `thread_max`, the parent's controls (stop, continue, cancel, close, priority) by marker and by
      `POST /api/threads/control`, the queue told to the parent, restart without double starts; black-box tests of
      spec 07's scenario with the fake Claude; docs (CONSOLE.md)
- [ ] 3. m196 (this change): thread references under each parent message with the frozen curved arrows (delegation, follow-up,
      result); the thread's header (back, title, one state, no threads button); on a desktop the thread opens in a
      second pane beside the parent (owner, 2026-12-10, after the Claude app's thread view; the prototype has no split
      view, so this is the one owner-asked addition), on a phone full screen with Back
- [ ] 4. m197: the threads panel: grouped by state, priority and prerequisites, the controls (same API); the parent's
      task list as a checklist card (owner, 2026-12-10, after the Claude app's to-do card): done struck through with a
      tick, running with a turning ring, queued dotted, blocked with a lock, the priority, Show more / Show less; a
      folded copy above the parent's message box and an "N threads" chip there that opens the panel
- [ ] 5. m198: one parent session per project, nothing deleted
- [ ] 6. m199: projects-first navigation (phone bottom nav, back stack, edge swipe; desktop panes)
- [ ] 7. m200: swipe a message to reply, the reply kept with the message
- [ ] 8. m201: chat list cards with Pin and Archive inside, source filter beside Search
- [ ] 9. m202: usage as two concentric rings, non-modal popover
- [ ] 10. m203: Settings (one title, General first, Updates in Console, Devices, project settings), new-project form
- [ ] 11. Final check against the prototype at 320, 390, 768, 1024, 1440, 1920 and 740×360, both languages and
      themes; archive m195
