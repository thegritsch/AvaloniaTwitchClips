using System.Windows.Input;

namespace ClipBrowser.ViewModels;

public sealed class Command(Action<object?> execute) : ICommand
{
    public Command(Action execute) : this(_ => execute()) { }
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute(parameter);
}
