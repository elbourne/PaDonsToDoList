using System.Windows.Documents;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace PaDonsToDoList;

// WPF's default TextBox menu is built internally. Provide an equivalent menu backed
// by the same WPF spelling engine so both mouse and keyboard highlighting can speak.
internal static class SpeakingSpellingMenu
{
    public static void Attach(TextBox editor, Action<string> announce)
    {
        var menu = new ContextMenu();
        // A non-null menu must already exist before ContextMenuOpening fires.
        menu.Items.Add(new MenuItem { Header = "Copy", Command = ApplicationCommands.Copy, CommandTarget = editor });
        editor.ContextMenu = menu;
        editor.ContextMenuOpening += (_, e) =>
        {
            menu.Items.Clear();
            int index = e.CursorLeft < 0 && e.CursorTop < 0
                ? editor.CaretIndex
                : editor.GetCharacterIndexFromPoint(Mouse.GetPosition(editor), true);

            SpellingError? error = FindError(editor, index);
            if (error is not null)
            {
                var suggestions = error.Suggestions.ToList();
                if (suggestions.Count == 0)
                    menu.Items.Add(new MenuItem { Header = "No spelling suggestions", IsEnabled = false });
                foreach (string suggestion in suggestions)
                {
                    string replacement = suggestion;
                    var item = Item(replacement, announce);
                    item.Click += (_, _) => error.Correct(replacement);
                    menu.Items.Add(item);
                }
                var ignore = Item("Ignore all", announce);
                ignore.Click += (_, _) => error.IgnoreAll();
                menu.Items.Add(ignore);
                menu.Items.Add(new Separator());
            }
            AddCommand(menu, editor, "Undo", ApplicationCommands.Undo, announce);
            menu.Items.Add(new Separator());
            AddCommand(menu, editor, "Cut", ApplicationCommands.Cut, announce);
            AddCommand(menu, editor, "Copy", ApplicationCommands.Copy, announce);
            AddCommand(menu, editor, "Paste", ApplicationCommands.Paste, announce);
            AddCommand(menu, editor, "Delete", EditingCommands.Delete, announce);
            menu.Items.Add(new Separator());
            AddCommand(menu, editor, "Select all", ApplicationCommands.SelectAll, announce);
        };
    }

    private static SpellingError? FindError(TextBox editor, int index)
    {
        if (index < 0 || editor.Text.Length == 0) return null;
        // The caret can be just past the last letter of a misspelled word.
        if (index < editor.Text.Length && editor.GetSpellingError(index) is { } current)
            return current;
        if (index > 0 && index <= editor.Text.Length)
            return editor.GetSpellingError(index - 1);
        return null;
    }

    private static SpokenMenuItem Item(string label, Action<string> announce)
    {
        // A TextBlock avoids treating underscores in suggestions as access keys.
        var item = new SpokenMenuItem(label, announce) { Header = new TextBlock { Text = label } };
        AutomationProperties.SetName(item, label);
        return item;
    }

    private static void AddCommand(ContextMenu menu, TextBox editor, string label, ICommand command, Action<string> announce)
    {
        var item = Item(label, announce);
        item.Command = command;
        item.CommandTarget = editor;
        menu.Items.Add(item);
    }

    private sealed class SpokenMenuItem : MenuItem
    {
        private readonly string label;
        private readonly Action<string> announce;
        public SpokenMenuItem(string label, Action<string> announce)
        {
            this.label = label;
            this.announce = announce;
        }
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            // IsHighlighted follows WPF menu navigation for keyboard and mouse.
            // Do not use Click or MouseEnter alone: these miss arrow-key navigation.
            if (e.Property == IsHighlightedProperty && e.NewValue is true && announce is not null)
                announce(label);
        }
    }
}

