using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LexiconUI;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

try
{
    var store = new LexiconStore(LexiconStore.DefaultPath);
    switch (args)
    {
        case ["suggest"]:
            WriteJson(GetSuggestion(store.Read()));
            break;
        case ["record-reply", var replyId] when !string.IsNullOrWhiteSpace(replyId):
            store.RecordUsage(Console.In.ReadToEnd(), replyId);
            break;
        case [] or ["--help"]:
            Console.WriteLine("LexiconBridge suggest | record-reply <reply-id>");
            Console.WriteLine("record-reply reads the final spoken text from standard input as UTF-8.");
            break;
        default:
            Console.Error.WriteLine("Use LexiconBridge --help for the available commands.");
            return 2;
    }
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or RegexMatchTimeoutException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

return 0;

static object? GetSuggestion(LexiconData data)
{
    if (data.Words.Count == 0 || Random.Shared.Next(100) >= data.Settings.InclusionChance)
        return null;

    var word = data.Words[Random.Shared.Next(data.Words.Count)];
    return new { word.Word, word.Russian, data.Settings.ExplainWords };
}

static void WriteJson(object? value) => Console.WriteLine(JsonSerializer.Serialize(value, JsonSerializerOptions.Web));
