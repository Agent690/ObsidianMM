using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>A command shown in the Ctrl+K palette. Only implemented actions may be registered.</summary>
public sealed record PaletteCommand(string Title, string Category, string Keywords, Action Execute);

/// <summary>
/// Ctrl+K command palette: filter by every typed word, move with arrow keys, run with Enter.
/// </summary>
public sealed class CommandPaletteViewModel : ObservableObject
{
    private readonly IReadOnlyList<PaletteCommand> _commands;
    private readonly Func<IEnumerable<PaletteCommand>>? _current;
    private bool _isOpen;
    private string _query = string.Empty;
    private PaletteCommand? _selected;

    /// <param name="commands">Commands that are always offered.</param>
    /// <param name="current">Commands that depend on the moment (such as switching to another game); asked for each time the list is filtered.</param>
    public CommandPaletteViewModel(IEnumerable<PaletteCommand> commands, Func<IEnumerable<PaletteCommand>>? current = null)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands.ToList();
        _current = current;

        OpenCommand = new RelayCommand(Open);
        CloseCommand = new RelayCommand(Close);
        ExecuteSelectedCommand = new RelayCommand(() => ExecuteSelected());
        MoveNextCommand = new RelayCommand(() => MoveSelection(1));
        MovePreviousCommand = new RelayCommand(() => MoveSelection(-1));

        Refilter();
    }

    public ObservableCollection<PaletteCommand> Results { get; } = [];

    public IRelayCommand OpenCommand { get; }

    public IRelayCommand CloseCommand { get; }

    public IRelayCommand ExecuteSelectedCommand { get; }

    public IRelayCommand MoveNextCommand { get; }

    public IRelayCommand MovePreviousCommand { get; }

    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    public string Query
    {
        get => _query;
        set
        {
            if (SetProperty(ref _query, value ?? string.Empty))
            {
                Refilter();
            }
        }
    }

    public PaletteCommand? SelectedCommand
    {
        get => _selected;
        set => SetProperty(ref _selected, value);
    }

    public bool HasResults => Results.Count > 0;

    public void Open()
    {
        Query = string.Empty;
        Refilter();
        IsOpen = true;
    }

    public void Close() => IsOpen = false;

    /// <summary>Runs the selected command and closes the palette. Returns false if nothing was selected.</summary>
    public bool ExecuteSelected()
    {
        var command = SelectedCommand;
        if (command is null)
        {
            return false;
        }

        Close();
        command.Execute();
        return true;
    }

    public void MoveSelection(int delta)
    {
        if (Results.Count == 0)
        {
            return;
        }

        var index = SelectedCommand is null ? -1 : Results.IndexOf(SelectedCommand);
        index = ((index + delta) % Results.Count + Results.Count) % Results.Count;
        SelectedCommand = Results[index];
    }

    private void Refilter()
    {
        var words = _query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Results.Clear();
        foreach (var command in _commands.Concat(_current?.Invoke() ?? []))
        {
            var haystack = $"{command.Title} {command.Category} {command.Keywords}";
            if (words.All(w => haystack.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                Results.Add(command);
            }
        }

        SelectedCommand = Results.FirstOrDefault();
        OnPropertyChanged(nameof(HasResults));
    }
}
