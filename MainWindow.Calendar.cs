using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PaDonsToDoList;

public partial class MainWindow
{
    private static DateOnly LocalToday => DateOnly.FromDateTime(DateTime.Today);
    private DateOnly calendarDate = LocalToday;
    private DateOnly? renderedMonth;
    private DateOnly? processedDay;
    private readonly Dictionary<DateOnly, Button> dayButtons = new();
    private bool updatingAgenda;
    private record AgendaRow(CalendarEntry Entry, string Detail)
    {
        public string Spoken => Detail + ". " + Entry.Text;
    }

    private static string ScheduledDetail(CalendarEntry e) =>
        "Scheduled task · " + e.StartDate.ToString("MMM d, yyyy", CultureInfo.CurrentCulture) +
        (e.Time.HasValue ? " · " + e.TimeText : "");

    private static string EventDetail(CalendarEntry e) =>
        "Event · " + e.TimeText + (e.StartDate != e.EndDate
            ? " · " + e.StartDate.ToString("MMM d") + "–" + e.EndDate.ToString("MMM d") : "");

    private TaskItem? LinkedTask(Guid id) =>
        lists.SelectMany(l => l).FirstOrDefault(t => !t.IsEvent && t.CalendarId == id);

    // The event rows are a view of the calendar, never persisted as to-do tasks.
    // Released tasks, in contrast, are persisted once and never automatically re-added.
    private bool SyncCalendar()
    {
        var today = LocalToday;
        var todayList = GetTasks(TaskBucket.Today);
        var events = data.CalendarEntries
            .Where(e => e.Kind == CalendarKind.Event && e.IsOn(today))
            .OrderBy(e => e.Time.HasValue).ThenBy(e => e.Time).ThenBy(e => e.Text)
            .Select(e => new TaskItem(e.Id, e.Text, TaskBucket.Today, null, e.Id, true, EventDetail(e)))
            .ToArray();
        bool changed = false;
        Guid? selected = Selected?.Id;
        bool wasQuiet = quiet;
        quiet = true;
        try
        {
            if (!todayList.Where(t => t.IsEvent).SequenceEqual(events))
            {
                foreach (var old in todayList.Where(t => t.IsEvent).ToArray()) todayList.Remove(old);
                for (int i = 0; i < events.Length; i++) todayList.Insert(i, events[i]);
                changed = true;
            }
            // Release all due/overdue scheduled tasks, including days the app was closed.
            var due = data.CalendarEntries.Where(e => e.Kind == CalendarKind.Task && !e.Released && e.StartDate <= today)
                .OrderBy(e => e.StartDate).ThenBy(e => e.Time).ToArray();
            int insertion = todayList.Count(t => t.IsEvent);
            foreach (var entry in due)
            {
                var existing = LinkedTask(entry.Id);
                if (existing is null)
                {
                    var task = new TaskItem(Guid.NewGuid(), entry.Text, TaskBucket.Today, null,
                        entry.Id, false, ScheduledDetail(entry));
                    todayList.Insert(insertion++, task);
                }
                int index = data.CalendarEntries.FindIndex(e => e.Id == entry.Id);
                data.CalendarEntries[index] = entry with { Released = true };
                changed = true;
            }
            // Keep active calendar tasks directly after event rows, including
            // calendar tasks already released by earlier versions of the app.
            int priorityIndex = todayList.Count(t => t.IsEvent);
            foreach (var scheduled in todayList.Where(t => IsPriorityTask(t)).ToArray())
            {
                int old = todayList.IndexOf(scheduled);
                if (old != priorityIndex)
                {
                    todayList.Move(old, priorityIndex);
                    changed = true;
                }
                priorityIndex++;
            }
            if (changed && selected is not null) SelectId(selected, false);
        }
        finally { quiet = wasQuiet; }
        return changed;
    }

    private void ProcessCalendarDay()
    {
        var today = LocalToday;
        if (processedDay == today) return;
        if (processedDay is not null) undo.Clear();
        processedDay = today;
        ArchiveOldCompletions();
        if (SyncCalendar()) Change();
        else RefreshCalendarDisplay();
    }

    private void ApplyCalendarVisibility(bool visible)
    {
        data.CalendarVisible = visible;
        CalendarPane.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        CalendarColumn.Width = visible ? new GridLength(290) : new GridLength(0);
        CalendarMenu.IsChecked = visible;
        MinWidth = visible ? 640 : 420;
        MinHeight = visible ? 590 : 300;
        if (visible && WindowState == WindowState.Normal)
        {
            Width = Math.Max(Width, MinWidth);
            Height = Math.Max(Height, MinHeight);
        }
        if (visible) RefreshCalendarDisplay();
    }

    private void CalendarToggle_Click(object sender, RoutedEventArgs e)
    {
        bool wasVisible = data.CalendarVisible;
        ApplyCalendarVisibility(!wasVisible);
        if (wasVisible) SelectId(Selected?.Id, true);
        Change();
    }

    private void CalendarPrevious_Click(object sender, RoutedEventArgs e) => MoveCalendarMonth(-1);
    private void CalendarNext_Click(object sender, RoutedEventArgs e) => MoveCalendarMonth(1);
    private void CalendarToday_Click(object sender, RoutedEventArgs e) => SelectCalendarDate(LocalToday, true, true);

    private void MoveCalendarMonth(int delta)
    {
        try { SelectCalendarDate(calendarDate.AddMonths(delta), true, true); }
        catch (ArgumentOutOfRangeException) { }
    }

    private void SelectCalendarDate(DateOnly date, bool focus, bool speak)
    {
        calendarDate = date;
        RefreshCalendarDisplay();
        if (focus && dayButtons.TryGetValue(date, out var button)) button.Focus();
        if (speak && data.ReadSelection)
        {
            int count = data.CalendarEntries.Count(c => c.IsOn(date));
            Say(date.ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture) + ". " +
                (count == 0 ? "No calendar entries." : $"{count} calendar {(count == 1 ? "entry" : "entries")}."));
        }
    }

    private void RefreshCalendarDisplay()
    {
        if (!initialized || !data.CalendarVisible) return;
        DateOnly month = new(calendarDate.Year, calendarDate.Month, 1);
        if (renderedMonth != month)
        {
            renderedMonth = month;
            CalendarMonthTitle.Text = month.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
            CalendarDays.Children.Clear();
            dayButtons.Clear();
            foreach (string day in new[] { "S", "M", "T", "W", "T", "F", "S" })
                CalendarDays.Children.Add(new TextBlock { Text = day, FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 3) });
            int offset = (int)month.DayOfWeek;
            int days = DateTime.DaysInMonth(month.Year, month.Month);
            for (int i = 0; i < 42; i++)
            {
                if (i < offset || i >= offset + days)
                {
                    CalendarDays.Children.Add(new Border { MinHeight = 28 });
                    continue;
                }
                DateOnly date = month.AddDays(i - offset);
                var button = new Button { Tag = date, MinHeight = 28, Margin = new Thickness(1),
                    Padding = new Thickness(1), FontSize = 12, HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center };
                button.Click += (_, _) => SelectCalendarDate(date, false, true);
                button.PreviewMouseLeftButtonDown += (_, e) =>
                {
                    if (e.ClickCount == 2) { SelectCalendarDate(date, false, false); EditCalendarEntry(null); e.Handled = true; }
                };
                button.PreviewKeyDown += CalendarDay_KeyDown;
                dayButtons.Add(date, button);
                CalendarDays.Children.Add(button);
            }
        }

        // Update the existing buttons instead of recreating them on every selection,
        // so keyboard focus and double-clicks remain intact.
        foreach (var pair in dayButtons)
        {
            var date = pair.Key;
            var button = pair.Value;
            int count = data.CalendarEntries.Count(e => e.IsOn(date));
            button.Content = date.Day.ToString();
            button.FontWeight = date == LocalToday || date == calendarDate ? FontWeights.Bold : FontWeights.Normal;
            button.IsTabStop = date == calendarDate;
            bool selected = date == calendarDate;
            button.ClearValue(Control.BorderBrushProperty);
            button.ClearValue(Control.BorderThicknessProperty);
            if (count > 0 && !SystemParameters.HighContrast)
            {
                // Yellow is reserved for dates containing calendar entries.
                button.Background = selected ? Brushes.Gold : Brushes.Khaki;
                button.Foreground = Brushes.Black;
                if (selected)
                {
                    button.SetResourceReference(Control.BorderBrushProperty, SystemColors.HighlightBrushKey);
                    button.BorderThickness = new Thickness(2);
                }
            }
            else if (selected || (count > 0 && SystemParameters.HighContrast))
            {
                button.SetResourceReference(Control.BackgroundProperty, SystemColors.HighlightBrushKey);
                button.SetResourceReference(Control.ForegroundProperty, SystemColors.HighlightTextBrushKey);
                if (selected)
                {
                    button.SetResourceReference(Control.BorderBrushProperty, SystemColors.WindowTextBrushKey);
                    button.BorderThickness = new Thickness(2);
                }
            }
            else
            {
                button.ClearValue(Control.BackgroundProperty);
                button.ClearValue(Control.ForegroundProperty);
            }
            string accessible = date.ToString("D", CultureInfo.CurrentCulture) +
                (date == LocalToday ? ", today" : "") +
                (count > 0 ? $", {count} calendar {(count == 1 ? "entry" : "entries")}" : ", no calendar entries");
            AutomationProperties.SetName(button, accessible);
            button.ToolTip = accessible;
        }
        CalendarDateTitle.Text = calendarDate.ToString("dddd, MMMM d", CultureInfo.CurrentCulture);
        RefreshAgenda();
    }

    private void CalendarDay_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || sender is not Button b || b.Tag is not DateOnly date) return;
        int delta = e.Key switch { Key.Left => -1, Key.Right => 1, Key.Up => -7, Key.Down => 7, _ => 0 };
        if (delta != 0)
        {
            try { SelectCalendarDate(date.AddDays(delta), true, true); } catch (ArgumentOutOfRangeException) { }
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            SelectCalendarDate(date, false, false);
            EditCalendarEntry(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Home)
        {
            SelectCalendarDate(LocalToday, true, true); e.Handled = true;
        }
    }

    private string AgendaDetail(CalendarEntry entry)
    {
        if (entry.Kind == CalendarKind.Event) return EventDetail(entry);
        var task = LinkedTask(entry.Id);
        string state = !entry.Released ? "Scheduled" : task is null || task.IsCompleted ? "Completed" : BucketName(task.Bucket);
        return "Task · " + entry.TimeText + " · " + state;
    }

    private void RefreshAgenda()
    {
        var oldId = (CalendarAgenda.SelectedItem as AgendaRow)?.Entry.Id;
        updatingAgenda = true;
        try
        {
            var rows = data.CalendarEntries.Where(e => e.IsOn(calendarDate))
                .OrderBy(e => e.Time.HasValue).ThenBy(e => e.Time).ThenBy(e => e.Text)
                .Select(e => new AgendaRow(e, AgendaDetail(e))).ToArray();
            CalendarAgenda.ItemsSource = rows;
            int index = Array.FindIndex(rows, r => r.Entry.Id == oldId);
            CalendarAgenda.SelectedIndex = index;
        }
        finally { updatingAgenda = false; }
        UpdateAgendaButtons();
    }

    private void UpdateAgendaButtons()
    {
        bool selected = CalendarAgenda.SelectedItem is AgendaRow;
        CalendarEditButton.IsEnabled = selected;
        CalendarDeleteButton.IsEnabled = selected;
    }
    private void CalendarAgenda_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized || updatingAgenda) return;
        UpdateAgendaButtons();
        if (data.ReadSelection && CalendarAgenda.SelectedItem is AgendaRow row) Say(row.Spoken);
    }
    private void CalendarAgenda_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!initialized || updatingAgenda || !data.ReadSelection || e.ClickCount != 1) return;
        if (e.OriginalSource is not DependencyObject source ||
            RowAt(CalendarAgenda, source)?.DataContext is not AgendaRow clicked) return;

        // Mouse-down happens before ListBox changes its selection. A new row is
        // announced by SelectionChanged; an already-selected row needs this
        // separate announcement because SelectionChanged won't fire again.
        if (CalendarAgenda.SelectedItem is AgendaRow selected && selected.Entry.Id == clicked.Entry.Id)
            Say(clicked.Spoken);
    }

    private void CalendarAgenda_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (CalendarAgenda.SelectedItem is AgendaRow row && e.OriginalSource is DependencyObject source &&
            RowAt(CalendarAgenda, source) is not null) EditCalendarEntry(row.Entry.Id);
    }

    private void CalendarAdd_Click(object sender, RoutedEventArgs e)
    {
        if (!data.CalendarVisible) ApplyCalendarVisibility(true);
        EditCalendarEntry(null);
    }
    private void CalendarEdit_Click(object sender, RoutedEventArgs e)
    {
        if (CalendarAgenda.SelectedItem is AgendaRow row) EditCalendarEntry(row.Entry.Id);
    }

    private void EditCalendarEntry(Guid? id)
    {
        CalendarEntry? old = id.HasValue ? data.CalendarEntries.FirstOrDefault(c => c.Id == id.Value) : null;
        if (id.HasValue && old is null) return;
        if (old is { Kind: CalendarKind.Task, Released: true })
        {
            var linked = LinkedTask(old.Id);
            if (linked is null || linked.IsCompleted)
            {
                MessageBox.Show(this, "This scheduled task has already been completed. Reopen or restore the task before rescheduling it.",
                    Title, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }
        var dialog = new CalendarEntryWindow(old?.StartDate ?? calendarDate, old, ReadSpellingOption) { Owner = this };
        // Prevent the day rollover from changing the linked task while editing.
        rollover.Stop();
        bool accepted;
        try { accepted = dialog.ShowDialog() == true; }
        finally { rollover.Start(); }
        if (!accepted || dialog.Result is not { } updated) { ProcessCalendarDay(); return; }
        Remember();
        bool priorQuiet = quiet;
        quiet = true;
        try
        {
            if (old is not null)
            {
                int index = data.CalendarEntries.FindIndex(c => c.Id == old.Id);
                if (old.Kind == CalendarKind.Task && old.Released && LinkedTask(old.Id) is { } linked)
                {
                    var list = GetTasks(linked.Bucket);
                    if (updated.StartDate > LocalToday)
                    {
                        list.Remove(linked);
                        updated = updated with { Released = false };
                    }
                    else
                    {
                        list[list.IndexOf(linked)] = linked with { Text = updated.Text, CalendarDetail = ScheduledDetail(updated) };
                    }
                }
                data.CalendarEntries[index] = updated;
            }
            else data.CalendarEntries.Add(updated);
            SyncCalendar();
        }
        finally { quiet = priorQuiet; }
        calendarDate = updated.StartDate;
        Change();
        if (data.CalendarVisible)
        {
            var rows = CalendarAgenda.ItemsSource as AgendaRow[];
            if (rows is not null) CalendarAgenda.SelectedIndex = Array.FindIndex(rows, r => r.Entry.Id == updated.Id);
        }
        if (data.ReadNewTask) Say((updated.Kind == CalendarKind.Event ? "Event saved. " : "Scheduled task saved. ") +
            updated.Text + ". " + updated.StartDate.ToString("D", CultureInfo.CurrentCulture));
        ProcessCalendarDay();
    }

    private void CalendarDelete_Click(object sender, RoutedEventArgs e)
    {
        if (CalendarAgenda.SelectedItem is not AgendaRow row) return;
        var entry = row.Entry;
        var linked = LinkedTask(entry.Id);
        string detail = linked is { IsCompleted: false }
            ? "\n\nThe corresponding unfinished task will also be removed from your list." :
            "\n\nCompleted task history will be retained.";
        if (MessageBox.Show(this, "Delete calendar entry \"" + entry.Text + "\"?" + detail, Title,
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Remember();
        bool priorQuiet = quiet;
        quiet = true;
        try
        {
            data.CalendarEntries.RemoveAll(c => c.Id == entry.Id);
            if (linked is not null)
            {
                var list = GetTasks(linked.Bucket);
                if (!linked.IsCompleted) list.Remove(linked);
                else list[list.IndexOf(linked)] = linked with { CalendarId = null, CalendarDetail = null };
            }
            SyncCalendar();
        }
        finally { quiet = priorQuiet; }
        Change();
    }
}
