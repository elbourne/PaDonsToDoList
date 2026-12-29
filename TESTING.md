# Windows test checklist — 0.06

- [ ] Build in Release and run; check Today, This Week and Long Term tabs.
- [ ] Back up the existing data folder before upgrade testing. Launch 0.02 with a copy of
  real 0.01 data; confirm all active tasks are migrated into Today in order, history retained,
  and list-v0.01.json preserved.
- [ ] Type a misspelled word in Add; confirm red underline, right-click suggestions and correction.
- [ ] Verify character echo, deletion echo, and full-task speech after pressing Enter.
- [ ] Add tasks in each tab; verify they stay separate, including after restart.
- [ ] Use arrows to move Today → This Week, This Week → Today, This Week → Long Term,
  and Long Term → This Week; verify destination ordering and no duplicates.
- [ ] Verify Alt+Left/Right and Ctrl+1/2/3.
- [ ] Navigate with Up/Down; check that each selected item is spoken. Click a new row and
  re-click a selected row; check automatic speech.
- [ ] Drag a task upward/downward, before and after another row. Test at the end of the
  unfinished section and with duplicate task text. Check Alt+Up/Down still works.
- [ ] Check a row; confirm it moves to bottom, strikes through, and stays visible.
- [ ] Check several tasks in each tab. Restart on the same day; verify completion remains.
- [ ] Uncheck a task; confirm it reopens and goes to the end of the unfinished section.
- [ ] Verify newly added tasks go above the completed tasks.
- [ ] Verify completed rows cannot be moved until reopened.
- [ ] Test midnight cleanup on disposable data: close the app, back up list.json,
  edit a completed task's CompletedAt timestamp to yesterday in the JSON, relaunch,
  confirm it moves into completion history with its original tab.
- [ ] Verify Undo for add, edit, reorder, transfer, complete, reopen, restore.
- [ ] Verify F6/F7/F8, speech toggles and persistence, font size, window placement,
  clipboard paste, and history restore. Check that spelling suggestions also work in Edit.
- [ ] Verify data saves automatically and the rolling backup is present.
- [ ] Publish a standalone executable using publish.bat and run it on Windows.

## 0.03 speech and spelling checks

- [ ] Open Speech > Settings and verify default rate +4, volume 100, Windows default voice.
- [ ] Verify the dropdown lists all SAPI voices available to the current app architecture.
- [ ] Preview a slower rate, faster rate, different voice and different volume.
- [ ] Stop the preview via Stop and F8. Preview a voice, Cancel, and confirm the old main voice remains.
- [ ] Select a voice, rate and volume, click OK, and verify normal task reading and typing echo use them.
- [ ] Restart and verify settings persist.
- [ ] Open a spelling menu by right-clicking a red-underlined typo in Add.
- [ ] Open the menu with Shift+F10 at a misspelled word; use Up/Down and listen to each highlighted suggestion.
- [ ] Confirm mouse highlighting speaks options too; click or press Enter on a suggestion to apply it.
- [ ] Test Ignore all, Undo, Cut, Copy, Paste, Delete, Select all, and Esc in the context menu.
- [ ] Repeat spelling menu tests in the F2 Edit dialog.
- [ ] Disable spelling menu speech in settings; verify menus remain functional but silent.
- [ ] Upgrade a copied 0.02 list: confirm tasks, tabs, history, and existing speech toggles are preserved.

## 0.04 calendar checks

Use disposable test data or back up the data folder first.

- [ ] Upgrade a copy of 0.03 data. Verify the three lists/history/speech settings
  are unchanged and list-v0.03.json is present.
- [ ] Launch, select a date, change months, use arrows and Home, and verify speech.
- [ ] Click Add entry, double-click a date, and press Enter on a date to schedule entries.
- [ ] Add a one-day all-day event today; verify it appears above tasks with no checkbox.
- [ ] Add a multi-day event spanning today and tomorrow; verify yellow highlights on both days.
- [ ] Add an event already ended; verify it appears in the historical calendar but not Today.
- [ ] Add a future task; verify it is not in Today before its date.
- [ ] Add a scheduled task for today and one for yesterday; both should appear exactly once.
- [ ] Reorder/transfer/complete/reopen scheduled tasks; verify calendar agenda status.
- [ ] Attempt to complete, transfer, or drag an event; verify that it stays fixed.
- [ ] Close and reopen repeatedly; verify events render once, tasks are never duplicated.
- [ ] Use disposable data to simulate rollover by changing event date range and task dates
  in list.json while closed. Verify expired events are gone and unreleased overdue tasks
  are brought forward. Verify completed scheduled tasks never reappear after archival.
- [ ] Edit a scheduled pending task to a future date and back to today; verify it leaves
  and re-enters Today exactly once. Edit an event date/time and verify updated row.
- [ ] Delete a scheduled entry with an active task; confirm linked task removed.
- [ ] Restore a completed scheduled task from history; verify its calendar status updates.
- [ ] Undo calendar add/edit/delete and task completion; verify links and entries are restored.
- [ ] Hide and show calendar, restart, verify visibility preference persists.
- [ ] Test a narrow window, keyboard focus, speech, and optional time/date validation.

## 0.05 calendar refinements
- [ ] Open existing 0.04 data containing events, scheduled tasks, ordinary tasks, and completed tasks.
  Today should show events first, incomplete scheduled tasks next, ordinary tasks next,
  and completed tasks last. The other two tabs retain their normal ordering.
- [ ] Add multiple due tasks, check/reopen a scheduled task, transfer it out and back,
  restore a scheduled task from history, and undo. Verify the priority grouping holds.
- [ ] Reorder and drag tasks within their groups. Verify ordinary tasks cannot be dragged
  above scheduled items in Today, and that scheduled tasks cannot be dragged into the ordinary group.
- [ ] Dates containing entries (including multi-day events) are yellow. Click a marked date
  and verify the darker yellow/selected border. Unmarked selected dates use the system highlight.
- [ ] Verify the larger month heading and live system-local clock/date.
- [ ] Hide/show calendar and confirm clock resumes visible with current time.

## 0.06 agenda speech regression
- [ ] Select a calendar date with an agenda entry. Click the entry and listen.
- [ ] Focus a task in Today, then click the same agenda row again. It should read again.
- [ ] Re-click the selected agenda item repeatedly; each click should read it once.
- [ ] Click another agenda entry: it should read once, not twice.
- [ ] Navigate the agenda with Up/Down; selection changes should still read.
- [ ] Disable automatic selection speech; clicking and navigating the agenda should be silent.
- [ ] Double-click an agenda item; the edit dialog should still open.
