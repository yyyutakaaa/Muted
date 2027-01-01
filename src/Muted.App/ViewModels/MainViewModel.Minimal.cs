using Muted.Core.Audio;
using Muted.Core.Settings;

namespace Muted.App.ViewModels;

/// <summary>
/// Minimal mode, for a PC that can hardly keep up: the basics, the lightest models and
/// nothing that moves. It is chosen when Muted starts, so switching it restarts Muted.
/// Everything it leaves out keeps its setting for when it is off again.
/// </summary>
internal sealed partial class MainViewModel
{
    private bool _minimalMode;

    // Minimal mode and the full Muted each remember their own mode. This is the one that
    // is not in use now.
    private SoundMode _otherMode = SoundMode.Game;

    /// <summary>Closes Muted and starts it again.</summary>
    public event EventHandler? RestartRequested;

    /// <summary>Whether this copy of Muted runs in Minimal mode. Only a restart changes it.</summary>
    public bool IsMinimal { get; private set; }

    /// <summary>The switch in Settings. It asks first, because Muted restarts for it.</summary>
    public bool MinimalMode
    {
        get => _minimalMode;
        set
        {
            if (value != _minimalMode)
            {
                // Not from in here: a question holds up the switch that was clicked.
                _uiContext.Post(_ => AskMinimalMode(value), null);
            }
        }
    }

    public bool CanUseMeeting => !IsMinimal;

    public string GameHint => IsMinimal
        ? "The lightest cleaning Muted has"
        : "Lighter, so your game keeps the processor";

    public string EverydayHint => IsMinimal
        ? "Cleans better, but uses more of your processor"
        : "The best sound for one voice";

    public string MeetingHint => IsMinimal
        ? "Meeting doesn't work in Minimal mode"
        : "Also takes out one other person in the room";

    private bool RemovesEcho => EchoCancellationEnabled && !IsMinimal;

    private void LoadMinimalSettings(AppSettings settings)
    {
        IsMinimal = _minimalMode = settings.MinimalMode;
        _mode = IsMinimal ? settings.MinimalSoundMode : settings.Mode;
        _otherMode = IsMinimal ? settings.Mode : settings.MinimalSoundMode;

        // Once a second is enough to read a number, and looking for apps that listen costs more.
        _meterTimer.Interval = TimeSpan.FromMilliseconds(IsMinimal ? 1_000 : 200);
        _featureTimer.Interval = TimeSpan.FromMilliseconds(IsMinimal ? 500 : 200);
        _listenersTimer.Interval = TimeSpan.FromSeconds(IsMinimal ? 10 : 2);

        foreach (var name in new[]
                 {
                     nameof(IsMinimal), nameof(MinimalMode), nameof(CanUseMeeting),
                     nameof(GameHint), nameof(EverydayHint), nameof(MeetingHint)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private AppSettings WithMinimalSettings(AppSettings settings) => settings with
    {
        MinimalMode = _minimalMode,
        Mode = IsMinimal ? _otherMode : Mode,
        MinimalSoundMode = IsMinimal ? Mode : _otherMode
    };

    private void AskMinimalMode(bool wanted)
    {
        var question = wanted
            ? "Muted restarts for this, so nobody hears you for a few seconds.\n\n" +
              "Noise removal, mute and your shortcuts keep working. Meeting, Remove echo, profiles, " +
              "the in-game indicator and the other extras are off until you switch back. " +
              "Muted remembers how you had them."
            : "Muted restarts for this, so nobody hears you for a few seconds. After that everything is back the way you had it.";
        var confirmed = System.Windows.MessageBox.Show(
            System.Windows.Application.Current.MainWindow,
            question,
            wanted ? "Turn on Minimal mode?" : "Turn off Minimal mode?",
            System.Windows.MessageBoxButton.OKCancel,
            System.Windows.MessageBoxImage.None) == System.Windows.MessageBoxResult.OK;
        if (confirmed)
        {
            _ = SwitchMinimalModeAsync(wanted);
        }
        else
        {
            OnPropertyChanged(nameof(MinimalMode));
        }
    }

    /// <summary>Restarts only once the choice is saved; otherwise Muted would come back the same.</summary>
    private async Task SwitchMinimalModeAsync(bool wanted)
    {
        _minimalMode = wanted;
        try
        {
            await SaveAsync();
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Save Minimal mode");
            _minimalMode = !wanted;
            OnPropertyChanged(nameof(MinimalMode));
            ErrorMessage = "Minimal mode could not be saved, so nothing changed.";
            return;
        }

        OnPropertyChanged(nameof(MinimalMode));
        RestartRequested?.Invoke(this, EventArgs.Empty);
    }
}
