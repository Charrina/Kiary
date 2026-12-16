using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kiary;

internal sealed record Entry(string Id, long CreatedAt, string Source, string Target, int Status, string Explanation)
{
    public string Summary { get; init; } = "";
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, List<Entry>>>), TypeInfoPropertyName = "Month")]
internal partial class DiaryJsonContext : JsonSerializerContext;

internal sealed class DiaryStore(string directory, Action ensureAvailable)
{
    public List<Entry> GetEntries(DateTime date, string language)
    {
        var month = ReadMonth(date);
        if (!month.TryGetValue(Day(date), out var languages) || !languages.TryGetValue(language, out var entries))
            return [];
        return entries.OrderBy(entry => entry.Source == "" && entry.Target == "" && entry.Status == 0 ? 1 : 0)
            .ThenByDescending(entry => entry.CreatedAt).ThenByDescending(entry => entry.Id, StringComparer.Ordinal).ToList();
    }

    public void CreateDraft(DateTime date, string language)
    {
        var createdAt = date.Date.Add(DateTime.Now.TimeOfDay);
        var entry = new Entry(Guid.NewGuid().ToString("N"), new DateTimeOffset(createdAt).ToUnixTimeMilliseconds(), "", "", 0, "");
        var month = ReadMonth(date);
        GetOrCreateEntries(month, date, language).Add(entry);
        WriteMonth(date, month);
    }

    public void UpdateText(DateTime date, string language, string id, string? source, string? target) =>
        Update(date, language, id, entry => entry with { Source = source ?? entry.Source, Target = target ?? entry.Target });

    public void UpdateStatus(DateTime date, string language, string id, int status, string explanation) =>
        UpdateResponse(date, language, id, status, entry => entry.Summary, explanation);

    public void UpdateResponse(DateTime date, string language, string id, int status, string summary, string explanation) =>
        UpdateResponse(date, language, id, status, _ => summary, explanation);

    private void UpdateResponse(DateTime date, string language, string id, int status, Func<Entry, string> summary, string explanation) =>
        Update(date, language, id, entry => entry with { Status = status, Summary = summary(entry), Explanation = explanation });

    public void Delete(DateTime date, string language, string id)
    {
        var month = ReadMonth(date);
        var entries = FindEntries(month, date, language);
        var index = entries.FindIndex(entry => entry.Id == id);
        if (index < 0)
            throw new InvalidDataException("Entry no longer exists.");
        entries.RemoveAt(index);
        if (entries.Count == 0)
        {
            var languages = month[Day(date)];
            languages.Remove(language);
            if (languages.Count == 0)
                month.Remove(Day(date));
        }
        WriteMonth(date, month);
    }

    public void Import(IEnumerable<(DateTime Date, Entry Entry)> legacyEntries, string language)
    {
        foreach (var group in legacyEntries.GroupBy(item => new DateTime(item.Date.Year, item.Date.Month, 1)))
        {
            var month = ReadMonth(group.Key);
            foreach (var item in group)
            {
                var entries = GetOrCreateEntries(month, item.Date, language);
                if (!entries.Any(entry => entry.Id == item.Entry.Id))
                    entries.Add(item.Entry);
            }
            WriteMonth(group.Key, month);
        }
    }

    private void Update(DateTime date, string language, string id, Func<Entry, Entry> change)
    {
        var month = ReadMonth(date);
        var entries = FindEntries(month, date, language);
        var index = entries.FindIndex(entry => entry.Id == id);
        if (index < 0)
            throw new InvalidDataException("Entry no longer exists.");
        entries[index] = change(entries[index]);
        WriteMonth(date, month);
    }

    private static string Day(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private string MonthPath(DateTime date) => Path.Combine(directory, date.ToString("yyyy-MM", CultureInfo.InvariantCulture) + ".json");

    private Dictionary<string, Dictionary<string, List<Entry>>> ReadMonth(DateTime date)
    {
        ensureAvailable();
        var path = MonthPath(date);
        if (!File.Exists(path))
            return new(StringComparer.Ordinal);
        using var stream = File.OpenRead(path);
        var month = JsonSerializer.Deserialize(stream, DiaryJsonContext.Default.Month)
            ?? throw new InvalidDataException("Empty month file.");
        foreach (var (day, languages) in month)
        {
            if (!DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                || parsed.Year != date.Year || parsed.Month != date.Month || languages == null)
                throw new InvalidDataException("Invalid day in month file.");
            foreach (var (language, entries) in languages)
            {
                if (string.IsNullOrWhiteSpace(language) || entries == null || entries.Any(entry => entry == null
                    || string.IsNullOrWhiteSpace(entry.Id) || entry.Source == null || entry.Target == null
                    || entry.Explanation == null || entry.Summary == null)
                    || entries.Select(entry => entry.Id).Distinct(StringComparer.Ordinal).Count() != entries.Count)
                    throw new InvalidDataException("Invalid entries in month file.");
            }
        }
        return month;
    }

    private void WriteMonth(DateTime date, Dictionary<string, Dictionary<string, List<Entry>>> month)
    {
        ensureAvailable();
        var path = MonthPath(date);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, month, DiaryJsonContext.Default.Month);
                stream.Flush(true);
            }
            ensureAvailable();
            File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static List<Entry> GetOrCreateEntries(Dictionary<string, Dictionary<string, List<Entry>>> month, DateTime date, string language)
    {
        var day = Day(date);
        if (!month.TryGetValue(day, out var languages))
            month.Add(day, languages = new(StringComparer.Ordinal));
        if (!languages.TryGetValue(language, out var entries))
            languages.Add(language, entries = []);
        return entries;
    }

    private static List<Entry> FindEntries(Dictionary<string, Dictionary<string, List<Entry>>> month, DateTime date, string language)
    {
        if (!month.TryGetValue(Day(date), out var languages) || !languages.TryGetValue(language, out var entries))
            throw new InvalidDataException("Entry no longer exists.");
        return entries;
    }
}
