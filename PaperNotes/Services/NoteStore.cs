using System.Text.Json;
using System.Text.Json.Serialization;
using PaperNotes.Models;

namespace PaperNotes.Services;

/// <summary>
/// JSON persistence for the single note. Takes a plain folder path so it stays
/// free of WinRT types (unit-testable); App composes it with
/// ApplicationData.Current.LocalFolder.Path.
/// </summary>
public sealed class NoteStore(string folderPath) : INoteStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private string NotePath => Path.Combine(folderPath, "note.json");
    private string BackupPath => Path.Combine(folderPath, "note.bak");

    public async Task<Note?> LoadAsync(CancellationToken ct = default)
    {
        if (!File.Exists(NotePath))
        {
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(NotePath, ct).ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize<NoteDto>(json, Options);
            if (dto?.Lines is not { Count: > 0 })
            {
                throw new JsonException("Missing lines.");
            }

            return new Note(dto.Title ?? string.Empty, dto.Lines);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // Corrupt or unreadable: move aside, never delete; treat as first run.
            try
            {
                File.Move(NotePath, BackupPath, overwrite: true);
            }
            catch (IOException)
            {
                // Even the move failed; leave the file for a later attempt.
            }

            return null;
        }
    }

    public async Task SaveAsync(Note note, CancellationToken ct = default)
    {
        Directory.CreateDirectory(folderPath);
        var json = JsonSerializer.Serialize(
            new NoteDto { Title = note.Title, Lines = [.. note.Lines] }, Options);
        await File.WriteAllTextAsync(NotePath, json, ct).ConfigureAwait(false);
    }

    private sealed class NoteDto
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("lines")]
        public List<string>? Lines { get; set; }
    }
}
