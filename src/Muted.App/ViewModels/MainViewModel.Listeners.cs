using System.Windows.Threading;
using Muted.Audio.Windows.Devices;
using Muted.Core.Audio;

namespace Muted.App.ViewModels;

/// <summary>Which apps record from the cable, and whether the microphone itself is any good.</summary>
internal sealed partial class MainViewModel
{
    private DispatcherTimer _listenersTimer = null!;
    private IReadOnlyList<string>? _listeners;
    private bool _readingListeners;
    private bool _listenersFailed;
    private string? _microphoneWarning;
    private string? _checkedMicrophoneId;

    /// <summary>The apps that hear you, or null while that is not known.</summary>
    public IReadOnlyList<string>? Listeners
    {
        get => _listeners;
        private set
        {
            if (ReferenceEquals(_listeners, value) ||
                (_listeners is not null && value is not null && _listeners.SequenceEqual(value)))
            {
                return;
            }

            _listeners = value;
            OnPropertyChanged();
            RaiseHomeStatus();
        }
    }

    /// <summary>Why this microphone cannot sound good, or null.</summary>
    public string? MicrophoneWarning
    {
        get => _microphoneWarning;
        private set => SetProperty(ref _microphoneWarning, value);
    }

    private void InitializeListeners()
    {
        _listenersTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _listenersTimer.Tick += (_, _) => _ = ReadListenersAsync();
        PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(SelectedInput) or nameof(IsRunning))
            {
                _ = CheckMicrophoneAsync();
            }
        };
    }

    /// <summary>Only looked up while there is a window to show it in.</summary>
    private void UpdateListenersTimer(bool wanted)
    {
        if (wanted == _listenersTimer.IsEnabled)
        {
            return;
        }

        if (wanted)
        {
            _listenersTimer.Start();
            _ = ReadListenersAsync();
        }
        else
        {
            _listenersTimer.Stop();
            Listeners = null;
        }
    }

    private async Task ReadListenersAsync()
    {
        if (_readingListeners || SelectedOutput?.Id is not { } cable)
        {
            return;
        }

        _readingListeners = true;
        try
        {
            var found = await Task.Run(() => CableListeners.Find(cable));
            if (_listenersTimer.IsEnabled)
            {
                Listeners = found;
            }
        }
        catch (Exception exception)
        {
            // Not knowing who listens changes nothing about the sound; say it once in the log.
            if (!_listenersFailed)
            {
                _listenersFailed = true;
                _log.Write(exception, "Look for apps that listen to the cable");
            }

            Listeners = null;
        }
        finally
        {
            _readingListeners = false;
        }
    }

    private async Task CheckMicrophoneAsync()
    {
        // The format of a Bluetooth headset only drops once its microphone is in use, so it
        // is read again when Muted starts.
        var id = SelectedInput?.Id;
        var key = $"{id}|{IsRunning}";
        if (!_initialized || key == _checkedMicrophoneId)
        {
            return;
        }

        _checkedMicrophoneId = key;
        if (id is null)
        {
            MicrophoneWarning = null;
            return;
        }

        try
        {
            var format = await Task.Run(() => WasapiDeviceCatalog.ReadMixFormat(id));
            if (key == _checkedMicrophoneId)
            {
                MicrophoneWarning = MicrophoneQuality.Warning(format);
            }
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Read microphone format");
            MicrophoneWarning = null;
        }
    }
}
