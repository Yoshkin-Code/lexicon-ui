using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace LexiconUI;

public partial class MainWindow : Window
{
    private readonly LexiconStore store = new(LexiconStore.DefaultPath);
    private LexiconSettings savedSettings = new();
    private List<LexiconWord> displayedWords = [];
    private int reviewCount = -1;

    public MainWindow()
    {
        InitializeComponent();
        var refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        refresh.Tick += (_, _) => Refresh();
        Loaded += (_, _) =>
        {
            Refresh(force: true);
            refresh.Start();
        };
        Closed += (_, _) => refresh.Stop();
    }

    private void Refresh(bool force = false, Guid? selection = null)
    {
        TryAccess(() =>
        {
            var data = store.Read();
            if (force || (SaveSettings.IsEnabled == false && savedSettings != data.Settings))
            {
                savedSettings = data.Settings;
                Chance.Text = savedSettings.InclusionChance.ToString(CultureInfo.InvariantCulture);
                Explain.IsChecked = savedSettings.ExplainWords;
                SaveSettings.IsEnabled = false;
            }

            var oldWords = data.Words.Count(word => word.IsOlderThan30Days);
            if (force || oldWords != reviewCount || !displayedWords.SequenceEqual(data.Words))
            {
                displayedWords = data.Words;
                reviewCount = oldWords;
                ShowWords(selection);
            }
        });
    }

    private void ShowWords(Guid? selection = null)
    {
        selection ??= (Words.SelectedItem as LexiconWord)?.Id;
        var visible = displayedWords
            .Where(word => OlderOnly.IsChecked != true || word.IsOlderThan30Days)
            .OrderBy(word => word.Word, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        Words.ItemsSource = visible;
        Words.SelectedItem = visible.Find(word => word.Id == selection);
        ReviewCount.Text = reviewCount switch
        {
            1 => "1 word to review for removal",
            > 1 => $"{reviewCount} words to review for removal",
            _ => ""
        };
        EmptyList.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyList.Text = OlderOnly.IsChecked == true ? "No words older than 30 days." : "Add a word to start your lexicon.";
    }

    private void FilterChanged(object sender, RoutedEventArgs e) => ShowWords();

    private void SettingsChanged(object sender, RoutedEventArgs e)
    {
        if (SaveSettings is not null)
            SaveSettings.IsEnabled = Chance.Text.Trim() != savedSettings.InclusionChance.ToString(CultureInfo.InvariantCulture)
                || Explain.IsChecked != savedSettings.ExplainWords;
    }

    private void SaveSettingsClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(Chance.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var chance)
            || chance is < 0 or > 100)
        {
            Status.Text = "Enter a whole percentage from 0 to 100.";
            Chance.Focus();
            return;
        }

        var settings = new LexiconSettings(chance, Explain.IsChecked == true);
        if (TryAccess(() => store.Update(data => data.Settings = settings)))
        {
            savedSettings = settings;
            Chance.Text = chance.ToString(CultureInfo.InvariantCulture);
            SaveSettings.IsEnabled = false;
            Status.Text = "Reply settings saved.";
        }
    }

    private void WordSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        EditWord.IsEnabled = DeleteWord.IsEnabled = Words.SelectedItem is LexiconWord;

    private void AddClick(object sender, RoutedEventArgs e) => OpenEditor(null);

    private void EditClick(object sender, RoutedEventArgs e)
    {
        if (Words.SelectedItem is LexiconWord word)
            OpenEditor(word);
    }

    private void WordsDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element is Visual && element is not DataGridRow)
            element = VisualTreeHelper.GetParent(element);
        if (element is DataGridRow { Item: LexiconWord word })
            OpenEditor(word);
    }

    private void OpenEditor(LexiconWord? original)
    {
        var id = original?.Id ?? Guid.NewGuid();
        var editor = new WordWindow(original, (word, russian) => store.Update(data =>
        {
            if (data.Words.Any(entry => entry.Id != id && string.Equals(entry.Word, word, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("That word is already in the lexicon.");

            if (original is null)
            {
                data.Words.Add(new LexiconWord(id, word, russian, DateTimeOffset.UtcNow, 0));
                return;
            }

            var index = data.Words.FindIndex(entry => entry.Id == id);
            if (index < 0)
                throw new InvalidOperationException("This word has been deleted. Close the editor to refresh the list.");
            data.Words[index] = data.Words[index] with { Word = word, Russian = russian };
        })) { Owner = this };

        if (editor.ShowDialog() == true)
        {
            if (original is null)
                OlderOnly.IsChecked = false;
            Status.Text = original is null ? "Word added." : "Word updated.";
        }
        Refresh(selection: id);
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if (Words.SelectedItem is not LexiconWord word
            || MessageBox.Show(this, $"Delete “{word.Word}”?", Title,
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        if (TryAccess(() => store.Update(data => data.Words.RemoveAll(entry => entry.Id == word.Id))))
        {
            Status.Text = "Word deleted.";
            Refresh();
        }
    }

    private void TranscriptClick(object sender, RoutedEventArgs e)
    {
        var dialog = new TranscriptWindow { Owner = this };
        if (dialog.ShowDialog() != true)
            return;

        if (TryAccess(() =>
        {
            var count = store.RecordUsage(dialog.Transcript.Text);
            Status.Text = count switch
            {
                0 => "No new occurrences. The text may have been counted already.",
                1 => "Counted 1 occurrence.",
                _ => $"Counted {count} occurrences."
            };
        }))
            Refresh();
    }

    private bool TryAccess(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or RegexMatchTimeoutException)
        {
            Status.Text = $"Unable to update or read the lexicon. {ex.Message}";
            return false;
        }
    }
}
