using System.Text.Json;
using System.Text.Json.Serialization;
using PaperNotes.Models;

namespace PaperNotes.Services;

/// <summary>
/// JSON persistence for the notebook (all sheets in one notes.json). Takes a
/// plain folder path so it stays free of WinRT types (unit-testable); App
/// composes it with ApplicationData.Current.LocalFolder.Path. A legacy
/// single-note note.json migrates to a one-sheet notebook on first load.
/// </summary>
public sealed class NoteStore(string folderPath) : INoteStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private string NotebookPath => Path.Combine(folderPath, "notes.json");
    private string LegacyNotePath => Path.Combine(folderPath, "note.json");
    private string BackupPath => Path.Combine(folderPath, "note.bak");

    public async Task<Notebook?> LoadAsync(CancellationToken ct = default)
    {
        if (File.Exists(NotebookPath))
        {
            return await LoadFileAsync(NotebookPath, ct).ConfigureAwait(false);
        }

        if (File.Exists(LegacyNotePath))
        {
            return await MigrateLegacyAsync(ct).ConfigureAwait(false);
        }

        return null;
    }

    public async Task SaveAsync(Notebook notebook, CancellationToken ct = default)
    {
        Directory.CreateDirectory(folderPath);
        var dto = new NotebookDto
        {
            Current = notebook.CurrentIndex,
            Notes = [.. notebook.Notes.Select(n => new NoteDto { Title = n.Title, Lines = [.. n.Lines] })],
        };
        var json = JsonSerializer.Serialize(dto, Options);
        await File.WriteAllTextAsync(NotebookPath, json, ct).ConfigureAwait(false);
    }

    private async Task<Notebook?> LoadFileAsync(string path, CancellationToken ct)
    {
        try
        {
            var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize<NotebookDto>(json, Options);
            if (dto?.Notes is not { Count: > 0 })
            {
                throw new JsonException("Missing notes.");
            }

            var notes = dto.Notes
                .Select(n => new Note(n.Title ?? string.Empty, n.Lines is { Count: > 0 } ? n.Lines : [string.Empty]))
                .ToList();
            return new Notebook(notes, Math.Clamp(dto.Current, 0, notes.Count - 1));
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            MoveAside(path);
            return null;
        }
    }

    private async Task<Notebook?> MigrateLegacyAsync(CancellationToken ct)
    {
        try
        {
            var json = await File.ReadAllTextAsync(LegacyNotePath, ct).ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize<NoteDto>(json, Options);
            if (dto?.Lines is not { Count: > 0 })
            {
                throw new JsonException("Missing lines.");
            }

            var notebook = new Notebook([new Note(dto.Title ?? string.Empty, dto.Lines)], 0);
            await SaveAsync(notebook, ct).ConfigureAwait(false);
            File.Delete(LegacyNotePath);
            return notebook;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            MoveAside(LegacyNotePath);
            return null;
        }
    }

    private void MoveAside(string path)
    {
        // Corrupt or unreadable: move aside, never delete; treat as first run.
        try
        {
            File.Move(path, BackupPath, overwrite: true);
        }
        catch (IOException)
        {
            // Even the move failed; leave the file for a later attempt.
        }
    }

    private sealed class NotebookDto
    {
        [JsonPropertyName("current")]
        public int Current { get; set; }

        [JsonPropertyName("notes")]
        public List<NoteDto>? Notes { get; set; }
    }

    private sealed class NoteDto
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("lines")]
        public List<string>? Lines { get; set; }
    }
}
