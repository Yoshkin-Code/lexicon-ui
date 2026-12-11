# Lexicon UI

A Windows editor for the word list behind a vocabulary coach: add, edit and delete the words you are
learning, keep their translations next to them, and see how often each one came up.

It pairs with the [lexicon skill](https://github.com/Yoshkin-Code/lexicon) and the
[lexicon widget](https://github.com/Yoshkin-Code/omalauncher-lexicon-widget): all of them read and write
the same plain JSON list, so a word added in one place shows up in the others.

## What it does

- **Add, edit and delete words** with their Russian translation. Leave the translation blank and an
  English entry is looked up through [MyMemory](https://mymemory.translated.net/doc/spec.php).
- **Reply settings** — how often a word may appear in a reply (0–100%, 25% by default), and whether the
  reply should explain the word it uses.
- **Review for removal** — words added more than 30 days ago are marked, and the list can be filtered to
  just those.
- **Times said** — paste a transcript of spoken replies and the editor counts how often each word
  occurred, ignoring repeats of the same text.
- **`LexiconBridge`, a command-line twin** over the same list, for scripts and agents:
  `suggest` picks a word to use in a reply, `record-reply <id>` records what was actually said.

## Requirements

- Windows 10 or 11.
- To build: the [.NET 10 SDK](https://dotnet.microsoft.com/download). To run a published build: the
  .NET Desktop Runtime 10.

## Build and run

```
dotnet build LexiconEditor/LexiconEditor.csproj -c Release
dotnet run --project LexiconEditor/LexiconEditor.csproj

dotnet publish LexiconEditor/LexiconEditor.csproj -c Release -o dist
dotnet publish LexiconBridge/LexiconBridge.csproj -c Release -o dist
```

## The word list

The editor keeps its data in `%LOCALAPPDATA%\Lexicon\lexicon.json`. Set `LEXICON_PATH` to use a file
somewhere else — the widget and the skill can point at the same path.

The file is plain JSON:

```json
{
  "settings": { "inclusionChance": 25, "explainWords": false },
  "words": [
    { "id": "…", "word": "sustainable", "russian": "устойчивый", "addedAt": "2026-12-07T10:00:00+00:00", "usageCount": 0 }
  ],
  "countedReplies": []
}
```

## LexiconBridge

```
LexiconBridge suggest
LexiconBridge record-reply <reply-id>
```

`suggest` prints the chosen word, its translation and the explanation flag as JSON, or `null` when no word
is due. `record-reply` reads the spoken text as UTF-8 from standard input and counts it once per reply id.

## License

MIT — see [LICENSE](LICENSE).
