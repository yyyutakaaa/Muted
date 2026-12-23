using System.ComponentModel;
using System.Windows;
using Muted.App.Infrastructure;
using Muted.App.Services;

namespace Muted.App;

/// <summary>Asks whether to install an update, and tells how a check went.</summary>
public partial class UpdateDialog : Window
{
    private Func<IProgress<double>, Task<bool>>? _install;
    private string? _releaseUrl;
    private bool _isInstalling;

    private UpdateDialog(Window? owner)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowFrame.Tint(this);

        if (owner is { IsVisible: true, WindowState: not WindowState.Minimized })
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            // Muted is in the tray: keep the question findable without a main window.
            Topmost = true;
            ShowInTaskbar = true;
        }
    }

    internal UpdateDialogResult Result { get; private set; } = UpdateDialogResult.Later;

    /// <summary>
    /// Asks whether to install <paramref name="update"/>. When the user agrees, the
    /// window stays open with a progress bar while <paramref name="install"/> runs.
    /// </summary>
    internal static UpdateDialogResult ShowUpdate(
        Window? owner,
        AvailableUpdate update,
        Func<IProgress<double>, Task<bool>> install)
    {
        var dialog = CreateUpdate(owner, update, install);
        dialog.ShowDialog();
        return dialog.Result;
    }

    internal static UpdateDialog CreateUpdate(
        Window? owner,
        AvailableUpdate update,
        Func<IProgress<double>, Task<bool>> install)
    {
        var dialog = new UpdateDialog(owner) { _install = install, _releaseUrl = update.ReleaseUrl };
        dialog.TitleText.Text = $"Muted {update.AvailableName} is available";
        dialog.MessageText.Text =
            $"You have {update.CurrentName}. Muted downloads the update, closes for a moment and starts again. " +
            "Your settings stay as they are.";
        dialog.ReleaseNotesLink.Visibility = string.IsNullOrWhiteSpace(update.ReleaseUrl)
            ? Visibility.Collapsed
            : Visibility.Visible;
        return dialog;
    }

    /// <summary>A one-button message such as "up to date" or "could not check".</summary>
    internal static void ShowNotice(Window? owner, string title, string message) =>
        CreateNotice(owner, title, message).ShowDialog();

    internal static UpdateDialog CreateNotice(Window? owner, string title, string message)
    {
        var dialog = new UpdateDialog(owner);
        dialog.TitleText.Text = title;
        dialog.MessageText.Text = message;
        dialog.SkipButton.Visibility = Visibility.Collapsed;
        dialog.LaterButton.Visibility = Visibility.Collapsed;
        dialog.PrimaryButton.Content = "OK";
        dialog.PrimaryButton.IsCancel = true;
        return dialog;
    }

    private async void PrimaryButton_OnClick(object sender, RoutedEventArgs eventArgs)
    {
        if (_install is null || Result == UpdateDialogResult.Failed)
        {
            Close();
            return;
        }

        _isInstalling = true;
        SkipButton.Visibility = Visibility.Collapsed;
        LaterButton.Visibility = Visibility.Collapsed;
        PrimaryButton.IsEnabled = false;
        ProgressPanel.Visibility = Visibility.Visible;
        SetProgress(0);

        var progress = new Progress<double>(SetProgress);
        bool started;
        try
        {
            started = await _install(progress);
        }
        catch (Exception)
        {
            started = false;
        }

        _isInstalling = false;
        if (started)
        {
            Result = UpdateDialogResult.Installing;
            Close();
            return;
        }

        Result = UpdateDialogResult.Failed;
        ProgressPanel.Visibility = Visibility.Collapsed;
        ReleaseNotesLink.Visibility = Visibility.Collapsed;
        TitleText.Text = "Update failed";
        MessageText.Text = "The update could not be downloaded or started. " +
                           "Check your internet connection and try again later.";
        PrimaryButton.Content = "Close";
        PrimaryButton.IsCancel = true;
        PrimaryButton.IsEnabled = true;
        PrimaryButton.Focus();
    }

    private void SetProgress(double value)
    {
        var clamped = Math.Clamp(value, 0, 1);
        ProgressFill.Value = clamped;
        ProgressPercent.Text = $"{clamped:P0}";
        ProgressLabel.Text = clamped >= 1 ? "Checking the download" : "Downloading";
    }

    private void SkipButton_OnClick(object sender, RoutedEventArgs eventArgs)
    {
        Result = UpdateDialogResult.Skip;
        Close();
    }

    private void LaterButton_OnClick(object sender, RoutedEventArgs eventArgs) => Close();

    private void ReleaseNotes_OnClick(object sender, RoutedEventArgs eventArgs)
    {
        if (!string.IsNullOrWhiteSpace(_releaseUrl))
        {
            Shell.Open(_releaseUrl);
        }
    }

    protected override void OnClosing(CancelEventArgs eventArgs)
    {
        // Closing mid-download would leave the update half done with nobody watching.
        eventArgs.Cancel = _isInstalling;
        base.OnClosing(eventArgs);
    }
}

internal enum UpdateDialogResult
{
    Later,
    Skip,
    Installing,
    Failed
}
