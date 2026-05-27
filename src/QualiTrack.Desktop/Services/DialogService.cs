using Microsoft.Win32;
using System.Windows;

namespace QualiTrack.Desktop.Services;

public interface IDialogService
{
    string? PickSaveLocation(string defaultName, string filter);
    void    ShowInfo (string title, string message, Action? onYes = null);
    void    ShowError(string title, string message);
    bool    Confirm  (string title, string message);
}

public sealed class DialogService : IDialogService
{
    public string? PickSaveLocation(string defaultName, string filter)
    {
        var dlg = new SaveFileDialog { FileName = defaultName, Filter = filter };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public void ShowInfo(string title, string message, Action? onYes = null)
    {
        var buttons = onYes is null ? MessageBoxButton.OK : MessageBoxButton.YesNo;
        var result  = MessageBox.Show(message, title, buttons, MessageBoxImage.Information);
        if (result == MessageBoxResult.Yes) onYes?.Invoke();
    }

    public void ShowError(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    public bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes;
}
