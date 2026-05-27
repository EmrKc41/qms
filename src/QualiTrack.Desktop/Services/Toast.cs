using MaterialDesignThemes.Wpf;

namespace QualiTrack.Desktop.Services;

/// <summary>
/// App-wide toast / snackbar dispatcher.  Any ViewModel can inject this
/// singleton and call <see cref="Info"/> / <see cref="Warn"/> / <see cref="Error"/>
/// to surface a message in the MainWindow's snackbar.
/// </summary>
public interface IToast
{
    SnackbarMessageQueue Queue { get; }
    void Info (string message);
    void Warn (string message);
    void Error(string message);
}

public sealed class Toast : IToast
{
    public SnackbarMessageQueue Queue { get; } =
        new(TimeSpan.FromSeconds(4));

    public void Info (string message) => Queue.Enqueue(message);
    public void Warn (string message) => Queue.Enqueue("⚠ "  + message);
    public void Error(string message) => Queue.Enqueue("⛔ " + message);
}
