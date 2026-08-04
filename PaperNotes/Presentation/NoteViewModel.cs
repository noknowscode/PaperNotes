using System.ComponentModel;
using Microsoft.UI.Dispatching;
using PaperNotes.Models;
using PaperNotes.Services;

namespace PaperNotes.Presentation;

/// <summary>
/// The stack of sheets: current note + pager + save status. Any edit signals
/// the 400ms debouncer; swap/new/discard persist promptly. Save callbacks run
/// on the thread pool, so the notebook snapshot is taken on the UI thread at
/// signal time and status changes are marshalled back.
/// </summary>
public sealed class NoteViewModel(INoteStore store, DispatcherQueue dispatcher)
    : INotifyPropertyChanged, IDisposable
{
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(400));

    private List<Note> _notes = [Note.Empty];
    private int _currentIndex;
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
                Raise(nameof(SaveStatus));
            }
        }
    }

    public Note CurrentNote => _notes[_currentIndex];

    public string PagerText => $"{_currentIndex + 1}/{_notes.Count}";

    public int CurrentIndex => _currentIndex;

    public IReadOnlyList<string> Titles => [.. _notes.Select(n => n.Title)];

    /// <summary>Jumps straight to a sheet from the index rail.</summary>
    public Note JumpTo(int index)
    {
        _currentIndex = Math.Clamp(index, 0, _notes.Count - 1);
        Raise(nameof(PagerText));
        ScheduleSave(SaveStatus);
        return CurrentNote;
    }

    /// <summary>Loads the persisted notebook, or starts fresh. Sets the entry status.</summary>
    public async Task<Note?> LoadAsync()
    {
        var notebook = await store.LoadAsync();
        if (notebook is not null)
        {
            _notes = [.. notebook.Notes];
            _currentIndex = notebook.CurrentIndex;
            SaveStatus = "restored";
            Raise(nameof(PagerText));
            return CurrentNote;
        }

        SaveStatus = "new sheet";
        return null;
    }

    /// <summary>Commits the editor's current content and schedules the debounced save.</summary>
    public void NoteEdited(string title, IReadOnlyList<string> lines)
    {
        var edited = new Note(title, lines);
        if (edited == CurrentNote || (edited.Title == CurrentNote.Title && lines.SequenceEqual(CurrentNote.Lines)))
        {
            return; // TextChanged echo after a restore/swap; identical content is not an edit.
        }

        _notes[_currentIndex] = edited;
        SaveStatus = "editing…";
        ScheduleSave("saved");
    }

    /// <summary>Moves to the next/previous sheet, wrapping at the ends.</summary>
    public Note SwapNote(bool forward)
    {
        _currentIndex = (_currentIndex + (forward ? 1 : -1) + _notes.Count) % _notes.Count;
        Raise(nameof(PagerText));
        ScheduleSave(SaveStatus); // persist the new position without changing the words
        return CurrentNote;
    }

    /// <summary>Slides a fresh sheet in after the current one.</summary>
    public Note NewNote()
    {
        _notes.Insert(_currentIndex + 1, Note.Empty);
        _currentIndex++;
        SaveStatus = "new sheet";
        Raise(nameof(PagerText));
        ScheduleSave("new sheet");
        return CurrentNote;
    }

    /// <summary>Throws the current sheet away. The last sheet is replaced by a blank one.</summary>
    public Note DiscardNote() => DeleteNote(_currentIndex);

    /// <summary>Removes any sheet from the stack (index rail / mobile index ×).</summary>
    public Note DeleteNote(int index)
    {
        index = Math.Clamp(index, 0, _notes.Count - 1);
        _notes.RemoveAt(index);
        if (_notes.Count == 0)
        {
            _notes.Add(Note.Empty);
        }

        if (index < _currentIndex)
        {
            _currentIndex--;
        }

        _currentIndex = Math.Min(_currentIndex, _notes.Count - 1);
        SaveStatus = "discarded";
        Raise(nameof(PagerText));
        ScheduleSave("discarded");
        return CurrentNote;
    }

    private void ScheduleSave(string statusAfter)
    {
        var snapshot = new Notebook([.. _notes], _currentIndex);
        _debouncer.OnError = _ => OnUi(() => SaveStatus = "couldn't save");
        _debouncer.Signal(async ct =>
        {
            await store.SaveAsync(snapshot, ct);
            OnUi(() => SaveStatus = statusAfter);
        });
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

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

    /// <summary>
    /// Window close can land inside the debounce window; cancelling the timer
    /// there would drop the last edit. Cancel, then write once, synchronously
    /// — a tiny local file on the way out.
    /// </summary>
    public void FlushPendingSave()
    {
        _debouncer.Dispose();
        try
        {
            store.SaveAsync(new Notebook([.. _notes], _currentIndex)).GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            // Closing; the status line is gone and the next launch restores.
        }
    }

    public void Dispose() => _debouncer.Dispose();
}
