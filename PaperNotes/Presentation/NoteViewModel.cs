using System.ComponentModel;
using Microsoft.UI.Dispatching;
using PaperNotes.Models;
using PaperNotes.Services;

namespace PaperNotes.Presentation;

/// <summary>
/// Title + lines + save status. Any edit signals the 400ms debouncer; the
/// debounced save reports back through the status words. Status changes are
/// marshalled to the UI thread (the debouncer fires on the thread pool).
/// </summary>
public sealed class NoteViewModel(INoteStore store, DispatcherQueue dispatcher)
    : INotifyPropertyChanged, IDisposable
{
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(400));

    private string _title = string.Empty;
    private IReadOnlyList<string> _lines = [string.Empty];
    private string _saveStatus = "new sheet";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string SaveStatus
    {
        get => _saveStatus;
        private set
        {
            if (_saveStatus != value)
            {
                _saveStatus = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveStatus)));
            }
        }
    }

    public string Title => _title;

    public IReadOnlyList<string> Lines => _lines;

    /// <summary>Loads the persisted note, or null on first run. Sets the entry status.</summary>
    public async Task<Note?> LoadAsync()
    {
        var note = await store.LoadAsync();
        if (note is not null)
        {
            _title = note.Title;
            _lines = note.Lines;
            SaveStatus = "restored";
        }
        else
        {
            SaveStatus = "new sheet";
        }

        return note;
    }

    /// <summary>Commits the editor's current content and schedules the debounced save.</summary>
    public void NoteEdited(string title, IReadOnlyList<string> lines)
    {
        // TextChanged is raised asynchronously, so a restore echoes back here
        // after load; identical content is not an edit.
        if (title == _title && lines.SequenceEqual(_lines))
        {
            return;
        }

        _title = title;
        _lines = lines;
        SaveStatus = "editing…";

        _debouncer.OnError = _ => OnUi(() => SaveStatus = "couldn't save");
        _debouncer.Signal(async ct =>
        {
            await store.SaveAsync(new Note(_title, _lines), ct);
            OnUi(() => SaveStatus = "saved");
        });
    }

    private void OnUi(Action action)
    {
        if (dispatcher.HasThreadAccess)
        {
            action();
        }
        else
        {
            dispatcher.TryEnqueue(() => action());
        }
    }

    public void Dispose() => _debouncer.Dispose();
}
