# PaDonsToDoList

Version 0.06 — a deliberately simple, keyboard-first Windows task list by Don Elbourne.

The order of each list is its priority. Add things, move them up or down, and check them off.
Unfinished tasks remain until you finish them or move them. No accounts, servers, or
complicated project-management features.

## Getting started

Requires the .NET 10 SDK and Windows 10/11. Open PaDonsToDoList.csproj in Visual Studio
with the .NET desktop development workload or open PowerShell in the project folder:

```powershell
dotnet run --project PaDonsToDoList.csproj
```

You can also double-click build.bat. The executable is in
`bin\Release\net10.0-windows\PaDonsToDoList.exe`.

### Upgrading from 0.01, 0.02, 0.03 or 0.04

Close the old app and replace the source/project files with the 0.06 package. Keep your .git
folder if the project is already a repository. Your tasks and history are stored separately
in your local application data. On opening 0.06 from 0.01, all old active tasks are migrated into
Today in their original order; old completion history is retained. A copy of the original
0.01 list file is saved in the data folder as list-v0.01.json. Do not run a 0.01 executable against the migrated data file. Existing tabs, completion records, and speech settings are retained. Schema 2 is migrated to schema 3 and the original file is copied to list-v0.03.json. Do not use an older executable with a migrated 0.04 or later list.

## The three lists

- Today: tasks you want to tackle today.
- This Week: tasks to work on this week.
- Long Term: bigger projects and reminders.

The three lists are independent; there is no automatic promotion or expiry of unfinished tasks.
Add tasks in whichever tab you select. Use the arrows on each task to transfer it to the
adjacent tab. For example, Today → This Week, This Week ← Today or → Long Term,
and Long Term ← This Week. Moving a task inserts it at the end of the destination's unfinished
tasks and keeps you on the source tab.

Drag and drop unfinished tasks within a tab to reorder them; dropping on the upper or lower
half of a row inserts before or after that row. Dropping on completed rows puts the task at
the end of the unfinished section. Completed tasks remain at the bottom and cannot be dragged
or transferred until reopened.

## Calendar

The calendar is on the right. Click a date and Add entry, or double-click a date.
The selected day's agenda shows calendar entries, including their optional times.
Dates containing entries are highlighted in yellow; the selected date has a distinct highlight. A live local clock and date display above the calendar updates every second. Use the month arrows or Today to navigate. Hide/show
the calendar with the toolbar button, View > Show calendar, or Ctrl+Shift+C.

- An **Event** has a start and inclusive end date (the same date for a one-day event)
  and an optional time. It is displayed at the top of Today on each day in its range.
  It has no checkbox; it disappears from the list the day after the end date.
  Past events remain in the calendar.
- A **Task** has one scheduled date and an optional time. On that date, it becomes an
  ordinary checkable task in Today, below events and above ordinary unfinished tasks.
  If the app is closed on that day, the task is added on the next launch. It stays
  until completed, even if overdue, and can be reordered within the scheduled-task group or transferred to other tabs. When moved back to Today or reopened, it returns to the priority group. Existing unfinished scheduled tasks in Today also move to that group on startup.
  The calendar retains the original scheduled date and shows the task's status.

Use Edit or double-click a calendar agenda entry to change its description, date, or time.
Editing an unfinished scheduled task to a future date removes it from the current list
and schedules it again. Completed scheduled tasks must be reopened/restored before
rescheduling. To change entry type, delete and recreate the entry. Deleting a scheduled
entry also removes its linked unfinished task after confirmation; completed history
is retained. Calendar additions, edits and deletions can be undone during the session.

Select a calendar date with the arrow keys, Enter to add, and Home to return to today.
In the agenda, use Up/Down, F2 or Enter to edit, and Delete to remove. Date selection
and agenda navigation are spoken when automatic selection reading is enabled. Clicking an already-selected agenda entry reads it again.
Calendar entries are saved locally with the task list. There are no external calendar
sync, recurring entries, alarms, or time-based popups in this version; optional times
are displayed, but items appear for the entire scheduled day. Day rollover is checked
every 20 seconds while the application is open and on startup.

## Completing tasks

Check the box beside a task (or press Space or Ctrl+Enter on a selected list row).
It moves to the bottom of its tab and displays a strike-through, remaining visible
for the rest of the calendar day. Uncheck it to reopen it and put it at the end of the
unfinished tasks.

At the next local calendar day, completed tasks are archived to Completion history.
If the app is left running, it checks for rollover every 20 seconds; if closed, it checks
on the next launch. The history can restore archived tasks to their original tab.
Undo supports list operations during the session; it is reset when completed tasks
are archived at day rollover.

## Spell check and speech

The Add field and the edit dialog use built-in WPF live US English spell check, with red
underlines and a right-click spelling suggestions menu. Navigate spelling suggestions with
Up/Down or the mouse and the highlighted option is read aloud. Press Enter or click to apply
the correction; Ignore all and standard edit commands are also included. Shift+F10 opens
the context menu from the keyboard at the caret.

The Add field echoes characters as they are typed, including spaces and common punctuation.
Deletions are announced. Adding a task speaks its text. Moving selection with Up/Down or
clicking a task reads the selected item; clicking the same item again reads it again.
Checking/reopening and transferring a task provide spoken feedback.

Speech uses the Windows desktop SAPI voices available to this executable. In **Speech >
Settings** (Ctrl+Shift+S), select any voice listed by SAPI, the Windows default, rate
(-10 to +10; new default +4), and volume (0–100%). Preview uses the current dialog values,
Stop/F8 stops the preview, Reset restores the defaults, and OK saves the changes. Cancel leaves
the main speech settings untouched. The spelling-menu speech can also be toggled here.
Some modern Windows OneCore voices are not registered with desktop SAPI; the installed
voices listed may also differ between 32-bit and 64-bit builds. There are separate toggles in
the Speech menu for typing echo, automatic reading of selected tasks, and reading new tasks.
F6/F7 provide manual reading regardless of the automatic-reading settings. Speech settings
are retained when you close the app. Reading continuously speaks the remaining task text
without moving the selection.

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| Enter / Ctrl+N | Begin entering a new task |
| Enter (in Add field) | Add task and keep entry focused |
| Escape (in Add field) | Return to list |
| Up / Down | Navigate and read selected item |
| F2 / double click | Edit a task |
| Alt+Up / Alt+Down | Reorder unfinished task |
| Alt+Left / Alt+Right | Transfer task to adjacent tab |
| Ctrl+1 / 2 / 3 | Today / This Week / Long Term |
| Space / Ctrl+Enter | Check or reopen selected task |
| Ctrl+Z | Undo last list operation (up to 100 per session) |
| Ctrl+C / Ctrl+V | Copy task / paste clipboard lines as tasks while list is focused |
| Ctrl+H | Completion history |
| Ctrl+S | Save or retry saving |
| Ctrl+Shift+S | Speech settings |
| Ctrl+Shift+C | Show/hide calendar |
| Ctrl+Shift+N | Add calendar entry for selected date |
| Shift+F10 | Context/spelling menu in a text field |
| Ctrl+Plus / Ctrl+Minus | Increase / decrease task text size |
| F6 | Read selected task |
| F7 / NumPad 0+Down | Read from selection to end (Num Lock on) |
| F8 | Stop speech |

## Local storage

`%LOCALAPPDATA%\PaDonsToDoList\list.json`

The rolling previous save is list.json.bak. Writes use a temporary file and replacement;
a corrupt primary file is preserved and the app attempts backup recovery. If both cannot
be read, it refuses to overwrite the list. Open the folder from File > Open data folder.
Copy the folder periodically if you want longer-term backups. Your data is never sent
over the internet and is not part of the Git repository.

## Build a standalone Windows executable

```powershell
.\publish.bat
```

The default runtime is win-x64. Pass win-x86 or win-arm64 to publish.bat if desired.
The output is publish\<runtime>\PaDonsToDoList.exe. The published executable includes
the .NET runtime and is unsigned.

## GitHub

The MIT license is included. To create a new repository:

```powershell
git init -b main
git add .
git commit -m "PaDonsToDoList 0.06"
```

For an existing repository, just add and commit the updated files.

## Verification

See TESTING.md for the Windows test checklist. This source package was generated and
statically checked in a Linux environment without the .NET SDK. WPF compilation, native
spell checking, speech, drag-and-drop and runtime operation must be verified on Windows.
