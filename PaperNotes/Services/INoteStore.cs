using PaperNotes.Models;

namespace PaperNotes.Services;

public interface INoteStore
{
    /// <summary>
    /// Loads the notebook, or null on first run. A corrupt file is moved
    /// aside (note.bak), never deleted. A legacy single-note file migrates
    /// to a one-sheet notebook.
    /// </summary>
    Task<Notebook?> LoadAsync(CancellationToken ct = default);

    Task SaveAsync(Notebook notebook, CancellationToken ct = default);
}
