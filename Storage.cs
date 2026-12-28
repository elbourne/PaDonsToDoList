using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PaDonsToDoList;

public enum TaskBucket { Today, ThisWeek, LongTerm }

public sealed record TaskItem(Guid Id, string Text, TaskBucket Bucket, DateTimeOffset? CompletedAt = null)
{
    [JsonIgnore] public bool IsCompleted => CompletedAt.HasValue;
}

public sealed record CompletedTask(string Text, DateTimeOffset CompletedAt,
    TaskBucket Bucket = TaskBucket.Today);

public sealed class ListData
{
    public int SchemaVersion { get; set; } = 2;
    // V0.01 stored strings in Tasks. Keep this property for migration only.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Tasks { get; set; }
    public List<TaskItem> Items { get; set; } = new();
    public List<CompletedTask> History { get; set; } = new();
    public double FontSize { get; set; } = 18;
    public double Width { get; set; } = 680;
    public double Height { get; set; } = 580;
    public double? Left { get; set; }
    public double? Top { get; set; }
    public bool Maximized { get; set; }
    public bool TypingEcho { get; set; } = true;
    public bool ReadSelection { get; set; } = true;
    public bool ReadNewTask { get; set; } = true;
    public string? SpeechVoiceId { get; set; }
    public int SpeechRate { get; set; } = 4;
    public int SpeechVolume { get; set; } = 100;
    public bool ReadSpellingMenu { get; set; } = true;
    public TaskBucket SelectedBucket { get; set; } = TaskBucket.Today;
}

internal static class Storage
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PaDonsToDoList");
    public static readonly string DataPath = Path.Combine(Folder, "list.json");
    private static readonly string BackupPath = DataPath + ".bak";
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static ListData Load(out string? notice)
    {
        notice = null;
        if (!File.Exists(DataPath) && !File.Exists(BackupPath)) return new ListData();
        try { return Read(DataPath); }
        catch (NotSupportedException) { throw; }
        catch (Exception original)
        {
            try
            {
                var recovered = Read(BackupPath);
                if (File.Exists(DataPath))
                {
                    string badPath = DataPath + ".damaged-" + Guid.NewGuid().ToString("N");
                    File.Move(DataPath, badPath);
                }
                notice = "Recovered your list from its backup. An unreadable original, if present, was preserved in the data folder.";
                return recovered;
            }
            catch (Exception backup)
            {
                throw new IOException($"Unable to read the list or its backup in {Folder}.\n{original.Message}\n{backup.Message}", backup);
            }
        }
    }

    private static ListData Read(string path)
    {
        var data = JsonSerializer.Deserialize<ListData>(File.ReadAllText(path), Options)
            ?? throw new InvalidDataException("Empty list file.");
        if (data.SchemaVersion > 2) throw new NotSupportedException("This list was saved by a newer version.");
        if (data.SchemaVersion == 1)
        {
            if (data.Tasks is null || data.Tasks.Any(t => t is null))
                throw new InvalidDataException("Invalid version 0.01 list.");
            // Preserve the original legacy file in addition to the rolling backup.
            string legacy = Path.Combine(Folder, "list-v0.01.json");
            if (!File.Exists(legacy)) File.Copy(path, legacy);
            data.Items = data.Tasks.Select(t => new TaskItem(Guid.NewGuid(), t, TaskBucket.Today)).ToList();
            data.Tasks = null;
            data.SchemaVersion = 2;
        }
        if (data.SchemaVersion != 2 || data.Items is null || data.History is null ||
            data.Items.Any(t => t is null || string.IsNullOrWhiteSpace(t.Text) || t.Id == Guid.Empty || !Enum.IsDefined(t.Bucket)) ||
            data.Items.Select(t => t.Id).Distinct().Count() != data.Items.Count ||
            data.History.Any(t => t is null || t.Text is null || !Enum.IsDefined(t.Bucket)) ||
            !Enum.IsDefined(data.SelectedBucket))
            throw new InvalidDataException("Unrecognized or damaged list file.");
        return data;
    }

    public static void Save(ListData data)
    {
        Directory.CreateDirectory(Folder);
        string temp = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, data, Options);
                stream.Flush(true);
            }
            if (File.Exists(DataPath)) File.Replace(temp, DataPath, BackupPath);
            else File.Move(temp, DataPath);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
