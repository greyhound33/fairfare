using System.Windows.Input;

namespace FairFare.UI.ViewModels;

public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    private readonly Action<object?>? _executeWithParameter;
    private readonly Predicate<object?>? _canExecuteWithParameter;

    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
        : this(() => execute(null), canExecute is null ? null : () => canExecute(null))
    {
        _executeWithParameter = execute;
        _canExecuteWithParameter = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) =>
        _canExecuteWithParameter?.Invoke(parameter) ?? canExecute?.Invoke() ?? true;

    public void Execute(object? parameter)
    {
        if (_executeWithParameter is not null)
        {
            _executeWithParameter(parameter);
            return;
        }

        execute();
    }
}