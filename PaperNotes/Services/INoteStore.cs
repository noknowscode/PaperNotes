using PaperNotes.Models;

namespace PaperNotes.Services;

public interface INoteStore
{
    /// <summary>Loads the note, or null on first run (including a corrupt file, which is moved aside).</summary>
    Task<Note?> LoadAsync(CancellationToken ct = default);

    Task SaveAsync(Note note, CancellationToken ct = default);
}
