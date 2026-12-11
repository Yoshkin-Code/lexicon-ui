using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;

namespace LexiconUI;

public partial class WordWindow : Window
{
    private static readonly HttpClient TranslationClient = new() { Timeout = TimeSpan.FromSeconds(6) };
    private readonly Action<string, string> save;
    private readonly CancellationTokenSource closed = new();
    private string? failedLookup;

    internal WordWindow(LexiconWord? original, Action<string, string> save)
    {
        this.save = save;
        InitializeComponent();
        Title = original is null ? "Add word" : "Edit word";
        WordInput.Text = original?.Word ?? "";
        RussianInput.Text = original?.Russian ?? "";
        ContentRendered += (_, _) => WordInput.Focus();
        Closed += (_, _) => closed.Cancel();
    }

    private void WordChanged(object sender, RoutedEventArgs e)
    {
        failedLookup = null;
        if (Message is not null)
            Message.Text = "";
    }

    private async void SaveClick(object sender, RoutedEventArgs e)
    {
        var word = WordInput.Text.Trim().Normalize();
        var russian = RussianInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(word))
        {
            Message.Text = "Enter a word or phrase.";
            WordInput.Focus();
            return;
        }

        if (russian.Length == 0 && failedLookup != word && Regex.IsMatch(word, "[a-zA-Z]")
            && !Regex.IsMatch(word, @"[^\p{IsBasicLatin}\p{IsLatin-1Supplement}\p{P}\p{Z}\p{M}]"))
        {
            SetBusy(true);
            Message.Text = "Looking up the Russian translation…";
            try
            {
                russian = await Translate(word, closed.Token);
                RussianInput.Text = russian;
            }
            catch (OperationCanceledException) when (closed.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or InvalidDataException)
            {
                failedLookup = word;
                Message.Text = "No translation was available. Enter it manually or select Save word again to save without it.";
                return;
            }
            finally
            {
                if (!closed.IsCancellationRequested)
                    SetBusy(false);
            }
        }

        try
        {
            save(word, russian);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Message.Text = ex.Message;
            return;
        }

        DialogResult = true;
    }

    private void SetBusy(bool busy) => SaveWord.IsEnabled = WordInput.IsEnabled = RussianInput.IsEnabled = !busy;

    private static async Task<string> Translate(string word, CancellationToken cancellationToken)
    {
        if (Encoding.UTF8.GetByteCount(word) > 500)
            throw new InvalidDataException();

        var response = await TranslationClient.GetFromJsonAsync<TranslationResponse>(
            $"https://api.mymemory.translated.net/get?langpair=en%7Cru&q={Uri.EscapeDataString(word)}", cancellationToken);
        var translation = WebUtility.HtmlDecode(response?.ResponseData?.TranslatedText)?.Trim();
        if (response?.ResponseStatus != 200 || string.IsNullOrWhiteSpace(translation) || !Regex.IsMatch(translation, @"\p{IsCyrillic}"))
            throw new InvalidDataException();
        return translation;
    }

    private sealed record TranslationResponse(int ResponseStatus, TranslationData? ResponseData);

    private sealed record TranslationData(string? TranslatedText);
}
