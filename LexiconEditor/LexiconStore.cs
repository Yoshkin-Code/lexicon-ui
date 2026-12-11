using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LexiconUI;

internal sealed record LexiconWord(
    Guid Id, string Word, string Russian, DateTimeOffset AddedAt, long UsageCount)
{
    public bool IsOlderThan30Days => DateTimeOffset.UtcNow - AddedAt > TimeSpan.FromDays(30);

    public string ReviewStatus => IsOlderThan30Days ? "Review for removal" : "";
}

internal sealed record LexiconSettings(int InclusionChance = 25, bool ExplainWords = false);

internal sealed class LexiconData
{
    public LexiconSettings Settings { get; set; } = new();
    public List<LexiconWord> Words { get; init; } = [];
    public HashSet<string> CountedReplies { get; init; } = [];
}

internal sealed class LexiconStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public LexiconStore(string path) => Path = System.IO.Path.GetFullPath(path);

    public string Path { get; }

    public static string DefaultPath => Environment.GetEnvironmentVariable("LEXICON_PATH")
        ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Lexicon", "lexicon.json");

    public LexiconData Read() => Access(static _ => false);

    public void Update(Action<LexiconData> change) => Access(data =>
    {
        change(data);
        return true;
    });

    public long RecordUsage(string text, string? replyId = null)
    {
        var spoken = Regex.Replace(text.Trim().Normalize().Replace('’', '\''), @"\s+", " ");
        if (spoken.Length == 0)
            return 0;

        var key = replyId is null ? "transcript:" + spoken : "reply:" + replyId;
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        long total = 0;
        Access(data =>
        {
            if (data.CountedReplies.Contains(id))
                return false;

            for (var index = 0; index < data.Words.Count; index++)
            {
                var entry = data.Words[index];
                var word = Regex.Replace(entry.Word.Trim().Normalize().Replace('’', '\''), @"\s+", " ");
                if (word.Length == 0)
                    continue;

                var occurrences = Regex.Count(spoken, $@"(?<![\p{{L}}\p{{M}}\p{{N}}_]){Regex.Escape(word)}(?![\p{{L}}\p{{M}}\p{{N}}_])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
                if (occurrences == 0)
                    continue;

                data.Words[index] = entry with { UsageCount = entry.UsageCount + occurrences };
                total += occurrences;
            }

            if (total > 0)
                data.CountedReplies.Add(id);
            return total > 0;
        });
        return total;
    }

    private LexiconData Access(Func<LexiconData, bool> change)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        using var guard = new Mutex(false, $"LexiconUI.{Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(Path.ToUpperInvariant())))}");
        try
        {
            if (!guard.WaitOne(TimeSpan.FromSeconds(2)))
                throw new IOException("The lexicon is busy. Please try again.");
        }
        catch (AbandonedMutexException)
        {
            // The previous process exited while holding the mutex. The data file was replaced atomically.
        }

        try
        {
            var data = File.Exists(Path)
                ? JsonSerializer.Deserialize<LexiconData>(File.ReadAllText(Path), JsonOptions)
                    ?? throw new JsonException("The lexicon file is empty.")
                : new LexiconData();
            if (change(data))
            {
                var temporaryPath = Path + ".tmp";
                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(data, JsonOptions));
                File.Move(temporaryPath, Path, overwrite: true);
            }
            return data;
        }
        finally
        {
            guard.ReleaseMutex();
        }
    }
}
