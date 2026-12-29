using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace PaDonsToDoList;

public partial class CalendarEntryWindow : Window
{
    private readonly CalendarEntry? existing;
    public CalendarEntry? Result { get; private set; }

    public CalendarEntryWindow(DateOnly date, CalendarEntry? entry, Action<string> announceSpelling)
    {
        existing = entry;
        InitializeComponent();
        Title = entry is null ? "Add calendar entry" : "Edit calendar entry";
        SpeakingSpellingMenu.Attach(DescriptionBox, announceSpelling);
        DescriptionBox.Text = entry?.Text ?? "";
        TypeBox.SelectedIndex = entry?.Kind == CalendarKind.Task ? 1 : 0;
        TypeBox.IsEnabled = entry is null; // Change type by deleting/recreating an entry.
        StartDateBox.SelectedDate = (entry?.StartDate ?? date).ToDateTime(TimeOnly.MinValue);
        EndDateBox.SelectedDate = (entry?.EndDate ?? date).ToDateTime(TimeOnly.MinValue);
        TimeBox.Text = entry?.Time?.ToString("h:mm tt", CultureInfo.CurrentCulture) ?? "";
        UpdateType();
        Loaded += (_, _) => { DescriptionBox.Focus(); DescriptionBox.SelectAll(); };
    }

    private void UpdateType()
    {
        if (EndDateBox is null || TypeHint is null) return;
        bool task = TypeBox.SelectedIndex == 1;
        EndDateBox.IsEnabled = !task;
        TypeHint.Text = task ? "Appears in Today on the scheduled date and stays until completed." :
            "Appears in Today on every day of the date range, then disappears.";
        if (task && StartDateBox.SelectedDate is { } start) EndDateBox.SelectedDate = start;
    }

    private void Type_Changed(object sender, SelectionChangedEventArgs e) => UpdateType();

    private void StartDate_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (EndDateBox is null || StartDateBox.SelectedDate is not { } start) return;
        if (EndDateBox.SelectedDate is not { } end || end < start || TypeBox.SelectedIndex == 1)
            EndDateBox.SelectedDate = start;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string text = DescriptionBox.Text.Trim();
        if (text.Length == 0) { ErrorText.Text = "Enter a description."; DescriptionBox.Focus(); return; }
        if (StartDateBox.SelectedDate is not { } start) { ErrorText.Text = "Select a valid date."; return; }
        bool task = TypeBox.SelectedIndex == 1;
        DateTime? end = task ? start : EndDateBox.SelectedDate;
        if (end is null || end.Value.Date < start.Date) { ErrorText.Text = "End date must be on or after the start date."; return; }
        TimeOnly? time = null;
        if (!string.IsNullOrWhiteSpace(TimeBox.Text))
        {
            if (!TimeOnly.TryParse(TimeBox.Text.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var value))
            { ErrorText.Text = "Enter a valid time, such as 2:30 PM, or leave it blank."; TimeBox.Focus(); return; }
            time = value;
        }
        Result = new CalendarEntry(existing?.Id ?? Guid.NewGuid(), text,
            task ? CalendarKind.Task : CalendarKind.Event, DateOnly.FromDateTime(start),
            DateOnly.FromDateTime(end.Value), time, existing?.Released ?? false);
        DialogResult = true;
    }
}
