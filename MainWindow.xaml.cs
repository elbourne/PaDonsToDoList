using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PaDonsToDoList;

public partial class MainWindow : Window
{
    private readonly ListData data;
    private readonly ObservableCollection<TaskItem>[] lists = { new(), new(), new() };
    private readonly Stack<Snapshot> undo = new();
    private readonly Speech speech = new();
    private readonly DispatcherTimer rollover = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly string? recoveryNotice;
    private bool initialized, quiet, dirty, dragging;
    private Point dragStart;
    private TaskItem? dragItem;
    private string lastEntry = "";
    private bool suppressEcho;
    private record Snapshot(TaskItem[] Tasks, CompletedTask[] History, CalendarEntry[] CalendarEntries, TaskBucket Bucket, Guid? Selected);
    private TaskBucket Bucket => (TaskBucket)Math.Clamp(Buckets.SelectedIndex, 0, 2);
    private ListBox ActiveList => GetList(Bucket);
    private ObservableCollection<TaskItem> Tasks => lists[(int)Bucket];
    private TaskItem? Selected => ActiveList.SelectedItem as TaskItem;
    private ListBox GetList(TaskBucket b) => b switch { TaskBucket.Today => TodayList, TaskBucket.ThisWeek => WeekList, _ => LongList };
    private ObservableCollection<TaskItem> GetTasks(TaskBucket b) => lists[(int)b];

    public MainWindow()
    {
        InitializeComponent();
        data = Storage.Load(out recoveryNotice);
        speech.Configure(data.SpeechVoiceId, data.SpeechRate, data.SpeechVolume);
        SpeakingSpellingMenu.Attach(Entry, ReadSpellingOption);
        foreach (var bucket in Enum.GetValues<TaskBucket>())
        {
            var list = GetTasks(bucket);
            foreach (var item in data.Items.Where(t => t.Bucket == bucket).OrderBy(t => t.IsCompleted)) list.Add(item);
            GetList(bucket).ItemsSource = list;
        }
        Buckets.SelectedIndex = (int)data.SelectedBucket;
        EchoMenu.IsChecked = data.TypingEcho;
        SelectionMenu.IsChecked = data.ReadSelection;
        NewSpeechMenu.IsChecked = data.ReadNewTask;
        ApplyFont(data.FontSize, false);
        Width = Math.Clamp(data.Width, MinWidth, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Clamp(data.Height, MinHeight, Math.Max(MinHeight, SystemParameters.WorkArea.Height));
        if (data.Left is double x && data.Top is double y &&
            x >= SystemParameters.VirtualScreenLeft && y >= SystemParameters.VirtualScreenTop &&
            x + 100 <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth &&
            y + 100 <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = x;
            Top = y;
        }
        if (data.Maximized) WindowState = WindowState.Maximized;
        initialized = true;
        ApplyCalendarVisibility(data.CalendarVisible);
        UpdateCount();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        ProcessCalendarDay();
        Select(0, true);
        if (recoveryNotice is not null)
            MessageBox.Show(this, recoveryNotice, Title, MessageBoxButton.OK, MessageBoxImage.Information);
        Save(); // also persists legacy migration
        rollover.Tick += (_, _) => ProcessCalendarDay();
        rollover.Start();
        UpdateClock();
        clock.Tick += (_, _) => UpdateClock();
        clock.Start();
    }

    private void UpdateClock()
    {
        DateTime now = DateTime.Now;
        ClockTime.Text = now.ToString("h:mm:ss tt", System.Globalization.CultureInfo.CurrentCulture);
        ClockDate.Text = now.ToString("dddd, MMMM d, yyyy", System.Globalization.CultureInfo.CurrentCulture);
    }

    private void ArchiveOldCompletions()
    {
        DateTime today = DateTime.Today;
        var expired = lists.SelectMany(l => l).Where(t => t.CompletedAt.HasValue &&
            t.CompletedAt.Value.ToLocalTime().Date < today).ToList();
        if (expired.Count == 0) return;
        var selectedId = Selected?.Id;
        quiet = true;
        try
        {
            foreach (var item in expired.OrderBy(t => t.CompletedAt))
            {
                data.History.Insert(0, new CompletedTask(item.Text, item.CompletedAt!.Value, item.Bucket, item.CalendarId));
                GetTasks(item.Bucket).Remove(item);
            }
            undo.Clear(); // do not resurrect expired completed rows after midnight
            SelectId(selectedId, false);
        }
        finally { quiet = false; }
        Change();
    }

    private void UpdateCount()
    {
        int events = Tasks.Count(t => t.IsEvent);
        CountText.Text = $"{Tasks.Count(t => !t.IsCompleted && !t.IsEvent)} remaining · {Tasks.Count(t => t.IsCompleted)} completed" +
            (events > 0 ? $" · {events} {(events == 1 ? "event" : "events")}" : "");
    }

    private void Select(int index, bool focus = false)
    {
        bool previous = quiet;
        quiet = true;
        try
        {
            if (Tasks.Count == 0)
            {
                ActiveList.SelectedIndex = -1;
                if (focus) FocusEntry();
                return;
            }
            index = Math.Clamp(index, 0, Tasks.Count - 1);
            ActiveList.SelectedIndex = index;
            ActiveList.ScrollIntoView(Tasks[index]);
            if (focus)
            {
                ActiveList.Focus();
                ActiveList.UpdateLayout();
                (ActiveList.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem)?.Focus();
            }
        }
        finally { quiet = previous; }
    }
    private void SelectId(Guid? id, bool focus)
    {
        int index = id.HasValue ? Tasks.ToList().FindIndex(t => t.Id == id.Value) : -1;
        Select(index < 0 ? 0 : index, focus);
    }
    private void FocusEntry() { Entry.Focus(); Entry.SelectAll(); }
    private void Remember()
    {
        if (undo.Count >= 100)
        {
            var recent = undo.Take(99).Reverse().ToArray();
            undo.Clear();
            foreach (var old in recent) undo.Push(old);
        }
        undo.Push(new Snapshot(lists.SelectMany(l => l).Where(t => !t.IsEvent).ToArray(),
            data.History.ToArray(), data.CalendarEntries.ToArray(), Bucket, Selected?.Id));
    }
    private void Change() { dirty = true; UpdateCount(); RefreshCalendarDisplay(); Save(); }
    private bool Save(bool showError = false)
    {
        try
        {
            data.Items = lists.SelectMany(l => l).Where(t => !t.IsEvent).ToList();
            data.FontSize = ActiveList.FontSize;
            data.SelectedBucket = Bucket;
            var bounds = RestoreBounds;
            if (!bounds.IsEmpty && bounds.Width >= MinWidth && bounds.Height >= MinHeight)
            {
                data.Width = bounds.Width; data.Height = bounds.Height;
                data.Left = bounds.Left; data.Top = bounds.Top;
            }
            data.Maximized = WindowState == WindowState.Maximized;
            Storage.Save(data);
            dirty = false;
            StatusText.Text = "Automatically saved";
            return true;
        }
        catch (Exception ex)
        {
            dirty = true;
            StatusText.Text = "Not saved — Ctrl+S to retry";
            if (showError) MessageBox.Show(this, "Could not save your list.\n\n" + ex.Message, Title,
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }
    private static int PendingCount(ObservableCollection<TaskItem> list) => list.Count(t => !t.IsCompleted);
    private static bool IsPriorityTask(TaskItem item) =>
        item.Bucket == TaskBucket.Today && !item.IsEvent && !item.IsCompleted && item.CalendarId.HasValue;

    private static int PriorityEnd(ObservableCollection<TaskItem> list) =>
        list.Count(t => t.IsEvent || IsPriorityTask(t));

    private static void InsertPendingTask(ObservableCollection<TaskItem> list, TaskItem item)
    {
        list.Insert(IsPriorityTask(item) ? PriorityEnd(list) : PendingCount(list), item);
    }

    private static int FirstMovableIndex(ObservableCollection<TaskItem> list, TaskItem item) =>
        IsPriorityTask(item) ? list.Count(t => t.IsEvent) : PriorityEnd(list);

    private static int LastMovableIndex(ObservableCollection<TaskItem> list, TaskItem item) =>
        IsPriorityTask(item) ? PriorityEnd(list) - 1 : PendingCount(list) - 1;

    private void AddLines(string value, bool fromEntry)
    {
        var lines = value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        if (lines.Length == 0) return;
        Remember();
        quiet = true;
        try
        {
            foreach (var line in lines)
                Tasks.Insert(PendingCount(Tasks), new TaskItem(Guid.NewGuid(), line, Bucket));
            if (fromEntry)
            {
                suppressEcho = true;
                try { Entry.Clear(); } finally { suppressEcho = false; }
            }
            Select(PendingCount(Tasks) - 1, !fromEntry);
            if (fromEntry) Entry.Focus();
        }
        finally { quiet = false; }
        Change();
        if (data.ReadNewTask) Say(string.Join(".\n", lines));
    }

    private void EditTask()
    {
        var task = Selected;
        if (task is null) return;
        if (task.CalendarId is { } calendarId && data.CalendarEntries.Any(c => c.Id == calendarId))
        { EditCalendarEntry(calendarId); return; }
        var editor = new TextBox { Text = task.Text, FontSize = ActiveList.FontSize, TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = false, MinHeight = 75, Padding = new Thickness(6), VerticalContentAlignment = VerticalAlignment.Center };
        SpellCheck.SetIsEnabled(editor, true);
        SpeakingSpellingMenu.Attach(editor, ReadSpellingOption);
        editor.Language = System.Windows.Markup.XmlLanguage.GetLanguage("en-US");
        AutomationProperties.SetName(editor, "Task text");
        var dialog = new Window { Title = "Edit task", Owner = this, Width = 520, Height = 195,
            MinWidth = 320, MinHeight = 170, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        var layout = new DockPanel { Margin = new Thickness(12) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0,10,0,0) };
        var ok = new Button { Content = "Save", IsDefault = true, MinWidth = 84, Padding = new Thickness(8,4,8,4) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 84, Margin = new Thickness(8,0,0,0) };
        ok.Click += (_,_) => { if (!string.IsNullOrWhiteSpace(editor.Text)) dialog.DialogResult = true; };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        DockPanel.SetDock(buttons, Dock.Bottom);
        layout.Children.Add(buttons); layout.Children.Add(editor);
        dialog.Content = layout;
        dialog.Loaded += (_,_) => { editor.Focus(); editor.SelectAll(); };
        if (dialog.ShowDialog() == true && editor.Text.Trim() != task.Text && Tasks.Contains(task))
        {
            Remember();
            quiet = true;
            try { Tasks[Tasks.IndexOf(task)] = task with { Text = editor.Text.Trim() }; SelectId(task.Id, true); }
            finally { quiet = false; }
            Change();
        }
        else SelectId(task.Id, true);
    }

    private void MoveTask(int delta)
    {
        var item = Selected;
        if (item is null || item.IsCompleted || item.IsEvent) return;
        int index = Tasks.IndexOf(item), target = index + delta;
        if (target < FirstMovableIndex(Tasks, item) || target > LastMovableIndex(Tasks, item)) return;
        Reorder(item, target);
    }
    private void Reorder(TaskItem item, int target)
    {
        var list = GetTasks(item.Bucket);
        int old = list.IndexOf(item);
        if (old < 0 || item.IsCompleted || item.IsEvent) return;
        target = Math.Clamp(target, FirstMovableIndex(list, item), LastMovableIndex(list, item));
        if (old == target) return;
        Remember();
        quiet = true;
        try { list.Move(old, target); SelectId(item.Id, true); }
        finally { quiet = false; }
        Change();
    }

    private void ToggleCompletion(TaskItem? item)
    {
        if (item is null || item.IsEvent) return;
        var list = GetTasks(item.Bucket);
        if (!list.Contains(item)) return;
        Remember();
        var changed = item with { CompletedAt = item.IsCompleted ? null : DateTimeOffset.Now };
        quiet = true;
        try
        {
            list.Remove(item);
            if (changed.IsCompleted) list.Add(changed);
            else InsertPendingTask(list, changed);
            SelectId(item.Id, true);
        }
        finally { quiet = false; }
        Change();
        if (data.ReadSelection) Say((changed.IsCompleted ? "Completed. " : "Reopened. ") + changed.Text);
    }
    private void Transfer(TaskItem? item, int delta)
    {
        if (item is null || item.IsCompleted || item.IsEvent) return;
        int index = (int)item.Bucket + delta;
        if (index < 0 || index > 2) return;
        var source = GetTasks(item.Bucket);
        if (!source.Contains(item)) return;
        var destination = GetTasks((TaskBucket)index);
        Remember();
        quiet = true;
        try
        {
            int old = source.IndexOf(item);
            source.Remove(item);
            InsertPendingTask(destination, item with { Bucket = (TaskBucket)index });
            Select(old, true);
        }
        finally { quiet = false; }
        Change();
        if (data.ReadSelection) Say("Moved to " + BucketName((TaskBucket)index) + ". " + item.Text);
    }

    private static string BucketName(TaskBucket b) => b switch { TaskBucket.Today => "Today", TaskBucket.ThisWeek => "This Week", _ => "Long Term" };
    private void Check_Click(object sender, RoutedEventArgs e) => ToggleCompletion((sender as FrameworkElement)?.DataContext as TaskItem);
    private void Earlier_Click(object sender, RoutedEventArgs e) => Transfer((sender as FrameworkElement)?.DataContext as TaskItem, -1);
    private void Later_Click(object sender, RoutedEventArgs e) => Transfer((sender as FrameworkElement)?.DataContext as TaskItem, 1);

    private void UndoChange()
    {
        if (!undo.TryPop(out var snapshot)) { StatusText.Text = "Nothing to undo"; return; }
        quiet = true;
        try
        {
            foreach (var list in lists) list.Clear();
            foreach (var task in snapshot.Tasks) GetTasks(task.Bucket).Add(task);
            data.History = snapshot.History.ToList();
            data.CalendarEntries = snapshot.CalendarEntries.ToList();
            SyncCalendar();
            Buckets.SelectedIndex = (int)snapshot.Bucket;
            SelectId(snapshot.Selected, true);
        }
        finally { quiet = false; }
        Change();
        ArchiveOldCompletions();
    }
    private void CopyTask()
    {
        if (Selected is not { } task) return;
        try { Clipboard.SetText(task.Text); } catch (Exception ex) { StatusText.Text = "Clipboard unavailable: " + ex.Message; }
    }
    private void PasteTasks()
    {
        try { if (Clipboard.ContainsText()) AddLines(Clipboard.GetText(), false); }
        catch (Exception ex) { StatusText.Text = "Clipboard unavailable: " + ex.Message; }
    }
    private void ApplyFont(double size, bool save = true)
    {
        foreach (var b in Enum.GetValues<TaskBucket>()) GetList(b).FontSize = Math.Clamp(size, 12, 100);
        Entry.FontSize = Math.Clamp(size, 12, 100);
        if (save) Change();
    }
    private void Say(string text, bool interrupt = true)
    {
        try { speech.Read(text, interrupt); }
        catch (Exception ex) { StatusText.Text = "Speech unavailable: " + ex.Message; }
    }
    private void SayItem(TaskItem item) => Say(item.SpokenText);
    private void ReadSelected(bool continuous)
    {
        if (Tasks.Count == 0) return;
        int index = Math.Max(0, ActiveList.SelectedIndex);
        if (!continuous) SayItem(Tasks[index]);
        else Say(string.Join(".\n", Tasks.Skip(index).Select(t => t.SpokenText)));
    }
    private void StopSpeech() { try { speech.Stop(); } catch (Exception ex) { StatusText.Text = "Speech error: " + ex.Message; } }

    private void Entry_TextChanged(object sender, TextChangedEventArgs e)
    {
        string current = ((TextBox)sender).Text;
        string previous = lastEntry;
        lastEntry = current;
        if (!initialized || suppressEcho || !data.TypingEcho || !Entry.IsKeyboardFocusWithin) return;
        int prefix = 0;
        while (prefix < current.Length && prefix < previous.Length && current[prefix] == previous[prefix]) prefix++;
        int suffix = 0;
        while (suffix < current.Length - prefix && suffix < previous.Length - prefix &&
               current[current.Length - 1 - suffix] == previous[previous.Length - 1 - suffix]) suffix++;
        string inserted = current.Substring(prefix, current.Length - prefix - suffix);
        if (inserted.Length == 0)
        {
            if (current.Length < previous.Length) Say("Deleted", false);
            return;
        }
        if (inserted.Length > 8) { Say(inserted, false); return; }
        foreach (char c in inserted) Say(c switch {
            ' ' => "space", '.' => "period", ',' => "comma", '?' => "question mark", '!' => "exclamation mark",
            '-' => "dash", '\'' => "apostrophe", '"' => "quote", ':' => "colon", ';' => "semicolon",
            _ => c.ToString()
        }, false);
    }
    private void ReadSpellingOption(string text)
    {
        if (data.ReadSpellingMenu) Say(text);
    }

    private void SpeechSettings_Click(object sender, RoutedEventArgs e) => ShowSpeechSettings();

    private void ShowSpeechSettings()
    {
        StopSpeech();
        var dialog = new SpeechSettingsWindow(data.SpeechVoiceId, data.SpeechRate,
            data.SpeechVolume, data.ReadSpellingMenu) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        data.SpeechVoiceId = dialog.VoiceId;
        data.SpeechRate = dialog.Rate;
        data.SpeechVolume = dialog.Volume;
        data.ReadSpellingMenu = dialog.ReadSpellingMenu;
        try { speech.Configure(data.SpeechVoiceId, data.SpeechRate, data.SpeechVolume); }
        catch (Exception ex) { MessageBox.Show(this, "Could not apply the speech settings.\n\n" + ex.Message, Title,
            MessageBoxButton.OK, MessageBoxImage.Warning); }
        Change();
    }

    private void SpeechOptions_Click(object sender, RoutedEventArgs e)
    {
        data.TypingEcho = EchoMenu.IsChecked;
        data.ReadSelection = SelectionMenu.IsChecked;
        data.ReadNewTask = NewSpeechMenu.IsChecked;
        Change();
    }
    private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized || quiet || dragging || !data.ReadSelection) return;
        if (sender is ListBox box && ReferenceEquals(box, ActiveList) && box.SelectedItem is TaskItem item)
            SayItem(item);
    }
    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized || quiet || !ReferenceEquals(e.Source, Buckets)) return;
        Select(Math.Max(0, ActiveList.SelectedIndex), false);
        Change();
        if (data.ReadSelection && Selected is { } item) SayItem(item);
    }
    private void SwitchTab(int index)
    {
        Buckets.SelectedIndex = Math.Clamp(index, 0, 2);
        Select(Math.Max(0, ActiveList.SelectedIndex), true);
    }

    private static T? Ancestor<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T found) return found;
            source = source is Visual || source is System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }
        return null;
    }
    private static ListBoxItem? RowAt(ListBox list, DependencyObject? source) =>
        source is null ? null : ItemsControl.ContainerFromElement(list, source) as ListBoxItem;
    private void List_MouseDown(object sender, MouseButtonEventArgs e)
    {
        dragItem = null;
        if (sender is not ListBox list || e.OriginalSource is not DependencyObject source) return;
        if (Ancestor<ButtonBase>(source) is not null) return;
        if (RowAt(list, source)?.DataContext is not TaskItem item) return;
        if (Equals(list.SelectedItem, item) && data.ReadSelection) SayItem(item);
        dragStart = e.GetPosition(list);
        if (!item.IsCompleted && !item.IsEvent) dragItem = item;
    }
    private void List_MouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not ListBox list || dragItem is null || e.LeftButton != MouseButtonState.Pressed || dragging) return;
        var p = e.GetPosition(list);
        if (Math.Abs(p.X - dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(p.Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var item = dragItem;
        dragItem = null;
        dragging = true;
        try { DragDrop.DoDragDrop(list, new DataObject("PaDons.TaskId", item.Id.ToString()), DragDropEffects.Move); }
        finally { dragging = false; }
    }
    private TaskItem? GetDragged(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("PaDons.TaskId") || e.Data.GetData("PaDons.TaskId") is not string text ||
            !Guid.TryParse(text, out var id)) return null;
        return Tasks.FirstOrDefault(t => t.Id == id && !t.IsCompleted && !t.IsEvent);
    }
    private void List_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = GetDragged(e) is null ? DragDropEffects.None : DragDropEffects.Move;
        if (e.Effects == DragDropEffects.Move && sender is ListBox list)
        {
            var p = e.GetPosition(list);
            if (p.Y < 25 || p.Y > list.ActualHeight - 25)
            {
                var scroll = FindDescendant<ScrollViewer>(list);
                if (p.Y < 25) scroll?.LineUp(); else scroll?.LineDown();
            }
        }
        e.Handled = true;
    }
    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) return found;
            var nested = FindDescendant<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }
    private void List_Drop(object sender, DragEventArgs e)
    {
        if (sender is not ListBox list || GetDragged(e) is not { } item) return;
        int insertion = PendingCount(Tasks);
        var row = RowAt(list, e.OriginalSource as DependencyObject);
        if (row?.DataContext is TaskItem target && !target.IsCompleted)
            insertion = Tasks.IndexOf(target) + (e.GetPosition(row).Y >= row.ActualHeight / 2 ? 1 : 0);
        int old = Tasks.IndexOf(item);
        if (old < insertion) insertion--;
        Reorder(item, insertion);
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void ShowHistory()
    {
        var window = new Window { Title = "Completion history", Owner = this, Width = 620, Height = 450,
            MinWidth = 360, MinHeight = 250, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        var panel = new DockPanel { Margin = new Thickness(12) };
        var hint = new TextBlock { Text = "Completed tasks are archived the next day.", Margin = new Thickness(0,0,0,8) };
        DockPanel.SetDock(hint, Dock.Top); panel.Children.Add(hint);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0,8,0,0) };
        var restore = new Button { Content = "Restore selected task", IsEnabled = false, Padding = new Thickness(12,5,12,5) };
        var close = new Button { Content = "Close", IsCancel = true, Padding = new Thickness(12,5,12,5), Margin = new Thickness(8,0,0,0) };
        buttons.Children.Add(restore); buttons.Children.Add(close);
        DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        var records = new ListBox { FontSize = ActiveList.FontSize, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(records, "Completed tasks");
        void Refresh()
        {
            records.Items.Clear();
            foreach (var record in data.History)
                records.Items.Add(new ListBoxItem { Content = new TextBlock {
                    Text = $"{record.CompletedAt.ToLocalTime():g} · {BucketName(record.Bucket)} — {record.Text}", TextWrapping = TextWrapping.Wrap },
                    Padding = new Thickness(5) });
            if (records.Items.Count > 0) records.SelectedIndex = 0;
            restore.IsEnabled = records.SelectedIndex >= 0;
            window.Title = $"Completion history ({data.History.Count})";
        }
        records.SelectionChanged += (_,_) => restore.IsEnabled = records.SelectedIndex >= 0;
        restore.Click += (_,_) =>
        {
            int i = records.SelectedIndex;
            if (i < 0 || i >= data.History.Count) return;
            var record = data.History[i];
            Remember();
            var list = GetTasks(record.Bucket);
            CalendarEntry? scheduled = record.CalendarId is { } cid && LinkedTask(cid) is null
                ? data.CalendarEntries.FirstOrDefault(c => c.Id == cid && c.Kind == CalendarKind.Task) : null;
            var item = new TaskItem(Guid.NewGuid(), scheduled?.Text ?? record.Text, record.Bucket,
                null, scheduled?.Id, false, scheduled is null ? null : ScheduledDetail(scheduled));
            InsertPendingTask(list, item);
            data.History.RemoveAt(i);
            Change(); Refresh();
        };
        records.PreviewKeyDown += (_,e) => {
            if (e.Key == Key.Enter && restore.IsEnabled) { restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); e.Handled = true; }
        };
        panel.Children.Add(records); window.Content = panel; Refresh();
        // Pause archiving while the modal history selection is open; refresh on return.
        rollover.Stop();
        try { window.Loaded += (_,_) => records.Focus(); window.ShowDialog(); }
        finally { rollover.Start(); ProcessCalendarDay(); }
        SelectId(Selected?.Id, true);
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        // Let the context menu process Enter, Escape and arrows before task shortcuts.
        if (Entry.ContextMenu?.IsOpen == true || Keyboard.FocusedElement is MenuItem) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        bool entry = Entry.IsKeyboardFocusWithin;
        bool list = ActiveList.IsKeyboardFocusWithin;
        bool calendarFocus = CalendarPane.IsKeyboardFocusWithin;
        bool agendaFocus = CalendarAgenda.IsKeyboardFocusWithin;
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        Action? action = null;
        if (list && key == Key.Down && Keyboard.IsKeyDown(Key.NumPad0)) action = () => ReadSelected(true);
        else if (list && key == Key.NumPad0) action = () => { };
        else if (key == Key.F6) action = () => ReadSelected(false);
        else if (key == Key.F7) action = () => ReadSelected(true);
        else if (key == Key.F8) action = StopSpeech;
        else if (agendaFocus && (key == Key.F2 || key == Key.Enter)) action = () => CalendarEdit_Click(this, new RoutedEventArgs());
        else if (agendaFocus && key == Key.Delete) action = () => CalendarDelete_Click(this, new RoutedEventArgs());
        else if (key == Key.F2 && !calendarFocus) action = EditTask;
        else if (alt && !calendarFocus && key == Key.Up) action = () => MoveTask(-1);
        else if (alt && !calendarFocus && key == Key.Down) action = () => MoveTask(1);
        else if (alt && !calendarFocus && key == Key.Left) action = () => Transfer(Selected, -1);
        else if (alt && !calendarFocus && key == Key.Right) action = () => Transfer(Selected, 1);
        else if (ctrl && key == Key.D1) action = () => SwitchTab(0);
        else if (ctrl && key == Key.D2) action = () => SwitchTab(1);
        else if (ctrl && key == Key.D3) action = () => SwitchTab(2);
        else if (ctrl && shift && key == Key.C) action = () => CalendarToggle_Click(this, new RoutedEventArgs());
        else if (ctrl && shift && key == Key.N) action = () => CalendarAdd_Click(this, new RoutedEventArgs());
        else if (ctrl && key == Key.N) action = FocusEntry;
        else if (ctrl && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && key == Key.S) action = ShowSpeechSettings;
        else if (ctrl && key == Key.S) action = () => Save(true);
        else if (ctrl && key == Key.H) action = ShowHistory;
        else if (ctrl && key == Key.Enter && !entry && !calendarFocus) action = () => ToggleCompletion(Selected);
        else if (ctrl && key == Key.Z && !entry) action = UndoChange;
        else if (ctrl && key == Key.C && list) action = CopyTask;
        else if (ctrl && key == Key.V && list) action = PasteTasks;
        else if (ctrl && (key == Key.Add || key == Key.OemPlus)) action = () => ApplyFont(ActiveList.FontSize + 2);
        else if (ctrl && (key == Key.Subtract || key == Key.OemMinus)) action = () => ApplyFont(ActiveList.FontSize - 2);
        else if (!ctrl && !alt && key == Key.Enter && entry) action = () => AddLines(Entry.Text, true);
        else if (!ctrl && !alt && key == Key.Enter && list) action = FocusEntry;
        else if (!ctrl && !alt && key == Key.Space && list) action = () => ToggleCompletion(Selected);
        else if (entry && key == Key.Escape) action = () => Select(Math.Max(0, ActiveList.SelectedIndex), true);
        if (action is not null) { e.Handled = true; action(); }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        ProcessCalendarDay();
        ArchiveOldCompletions();
        if (!Save(true) && dirty &&
            MessageBox.Show(this, "The current list could not be saved. Exit anyway?", Title,
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        { e.Cancel = true; return; }
        rollover.Stop(); clock.Stop(); speech.Dispose();
    }
    private void New_Click(object s, RoutedEventArgs e) => FocusEntry();
    private void Add_Click(object s, RoutedEventArgs e) => AddLines(Entry.Text, true);
    private void Edit_Click(object s, RoutedEventArgs e) => EditTask();
    private void Up_Click(object s, RoutedEventArgs e) => MoveTask(-1);
    private void Down_Click(object s, RoutedEventArgs e) => MoveTask(1);
    private void EarlierMenu_Click(object s, RoutedEventArgs e) => Transfer(Selected, -1);
    private void LaterMenu_Click(object s, RoutedEventArgs e) => Transfer(Selected, 1);
    private void Complete_Click(object s, RoutedEventArgs e) => ToggleCompletion(Selected);
    private void Undo_Click(object s, RoutedEventArgs e) => UndoChange();
    private void Copy_Click(object s, RoutedEventArgs e) => CopyTask();
    private void Paste_Click(object s, RoutedEventArgs e) => PasteTasks();
    private void Save_Click(object s, RoutedEventArgs e) => Save(true);
    private void History_Click(object s, RoutedEventArgs e) => ShowHistory();
    private void Larger_Click(object s, RoutedEventArgs e) => ApplyFont(ActiveList.FontSize + 2);
    private void Smaller_Click(object s, RoutedEventArgs e) => ApplyFont(ActiveList.FontSize - 2);
    private void ResetFont_Click(object s, RoutedEventArgs e) => ApplyFont(18);
    private void ReadSelected_Click(object s, RoutedEventArgs e) => ReadSelected(false);
    private void ReadAll_Click(object s, RoutedEventArgs e) => ReadSelected(true);
    private void Stop_Click(object s, RoutedEventArgs e) => StopSpeech();
    private void Exit_Click(object s, RoutedEventArgs e) => Close();
    private void TaskList_DoubleClick(object s, MouseButtonEventArgs e)
    {
        if (s is ListBox box && e.OriginalSource is DependencyObject source &&
            Ancestor<ButtonBase>(source) is null && RowAt(box, source) is not null) EditTask();
    }
    private void DataFolder_Click(object s, RoutedEventArgs e)
    {
        try { Directory.CreateDirectory(Storage.Folder); Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Storage.Folder + "\"") { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, Title); }
    }
    private void Help_Click(object s, RoutedEventArgs e) => MessageBox.Show(this,
        "Enter / Ctrl+N: new task\nUp / Down: navigate and read\nF2: edit\nAlt+Up / Down: reorder\nAlt+Left / Right: move to earlier / later list\nCtrl+1 / 2 / 3: switch tabs\nSpace / Ctrl+Enter: check or reopen\nCtrl+Z: undo\nCtrl+C / V: copy or paste tasks\nCtrl+H: history\nCtrl+S: save\nCtrl+Shift+S: speech settings\nCtrl+Shift+C: show/hide calendar\nCtrl+Shift+N: add calendar entry\nCalendar arrows: navigate dates; Enter: add entry\nAgenda F2/Enter: edit; Delete: remove\nCtrl+Plus / Minus: text size\nF6: read selected\nF7 or NumPad 0+Down: read from selection (Num Lock on)\nF8: stop speech\nEscape: return from entry to list",
        "Keyboard shortcuts", MessageBoxButton.OK, MessageBoxImage.Information);
    private void About_Click(object s, RoutedEventArgs e) => MessageBox.Show(this,
        "PaDonsToDoList 0.06\nA simple keyboard-first Windows to-do list.\nYour tasks are kept locally on your computer.",
        "About", MessageBoxButton.OK, MessageBoxImage.Information);
}
