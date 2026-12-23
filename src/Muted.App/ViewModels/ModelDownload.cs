using System.IO;
using System.Net.Http;
using Muted.App.Infrastructure;
using Muted.App.Services;
using Muted.Audio.Windows.Speech;

namespace Muted.App.ViewModels;

/// <summary>
/// The models for one feature that not everyone needs, so they are fetched when somebody
/// asks for that feature. Nothing is downloaded without a click.
/// </summary>
internal sealed class ModelDownload : ObservableObject
{
    private readonly ModelPack _pack;
    private readonly FileLog _log;
    private readonly Func<IReadOnlyList<ModelFile>, IProgress<double>, CancellationToken, Task> _download;
    private CancellationTokenSource? _cancellation;
    private bool _isInstalled;
    private bool _isBusy;
    private double _progress;
    private string _error = string.Empty;

    public ModelDownload(
        ModelPack pack,
        FileLog log,
        Func<IReadOnlyList<ModelFile>, IProgress<double>, CancellationToken, Task>? download = null)
    {
        _pack = pack;
        _log = log;
        _download = download ?? DownloadAsync;
        _isInstalled = pack.IsInstalled;
        StartCommand = new AsyncRelayCommand(StartAsync, () => !IsInstalled && !IsBusy);
        CancelCommand = new RelayCommand(() => _cancellation?.Cancel(), () => IsBusy);
    }

    /// <summary>Raised on the UI thread once every file is in.</summary>
    public event EventHandler? Installed;

    public AsyncRelayCommand StartCommand { get; }

    public RelayCommand CancelCommand { get; }

    public bool IsInstalled
    {
        get => _isInstalled;
        private set => SetProperty(ref _isInstalled, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                StartCommand.RaiseCanExecuteChanged();
                CancelCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(Text));
            }
        }
    }

    /// <summary>0 to 1.</summary>
    public double Progress
    {
        get => _progress;
        private set
        {
            if (SetProperty(ref _progress, value))
            {
                OnPropertyChanged(nameof(Text));
            }
        }
    }

    public string ActionText => $"Download {_pack.MissingMegabytes} MB";

    public string Text => IsBusy ? $"Downloading, {Progress * 100:0}%"
        : _error.Length > 0 ? _error
        : "Needed once. It comes from Muted's own GitHub page, and your sound stays on this PC.";

    private async Task StartAsync()
    {
        _error = string.Empty;
        Progress = 0;
        IsBusy = true;
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        try
        {
            await _download(_pack.Missing, new Progress<double>(value => Progress = value), cancellation.Token);
            IsInstalled = _pack.IsInstalled;
        }
        catch (OperationCanceledException)
        {
            // The user changed their mind.
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or InvalidDataException or UnauthorizedAccessException)
        {
            _log.Write(exception, "Download models");
            _error = "The download did not work. Check your internet connection and try again.";
        }
        finally
        {
            _cancellation = null;
            IsBusy = false;
            OnPropertyChanged(nameof(ActionText));
            OnPropertyChanged(nameof(Text));
        }

        if (IsInstalled)
        {
            Installed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Cancel() => _cancellation?.Cancel();

    private static async Task DownloadAsync(IReadOnlyList<ModelFile> files, IProgress<double> progress, CancellationToken cancellation)
    {
        using var client = ModelDownloader.CreateClient();
        await new ModelDownloader(client).DownloadAsync(files, progress, cancellation);
    }
}
