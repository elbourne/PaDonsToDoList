# Windows test checklist — 0.03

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
