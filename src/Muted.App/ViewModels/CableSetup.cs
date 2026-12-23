using System.IO;
using System.Windows.Threading;
using Muted.App.Infrastructure;
using Muted.App.Services;

namespace Muted.App.ViewModels;

/// <summary>
/// Walks somebody without a virtual cable through installing VB-CABLE: its site, the ZIP in
/// their Downloads folder, who signed the setup, and Windows asking for permission.
/// </summary>
internal sealed class CableSetup : ObservableObject
{
    private const string Site = "https://vb-audio.com/Cable/";

    /// <summary>After this long the user is doing something else.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(15);

    private enum Step
    {
        Get,
        Waiting,
        Ready,
        NotSigned,
        Installing,
        Installed
    }

    private readonly FileLog _log;
    private readonly Action _openSite;
    private readonly Func<string?> _findDownload;
    private readonly Func<string, string> _unpack;
    private readonly Func<string, string?> _publisher;
    private readonly Func<string, string, Task<bool>> _run;
    private readonly Action<string> _showFolder;
    private readonly Func<string?> _pickZip;
    private DispatcherTimer? _timer;
    private DateTime _waitingSince;
    private bool _looking;
    private Step _step;
    private string _setup = string.Empty;
    private string _signedBy = string.Empty;
    private string _problem = string.Empty;

    public CableSetup(
        FileLog log,
        Action? openSite = null,
        Func<string?>? findDownload = null,
        Func<string, string>? unpack = null,
        Func<string, string?>? publisher = null,
        Func<string, string, Task<bool>>? run = null,
        Action<string>? showFolder = null,
        Func<string?>? pickZip = null)
    {
        _log = log;
        _openSite = openSite ?? (() => Shell.Open(Site));
        _findDownload = findDownload ?? (() => CableInstaller.FindDownload(CableInstaller.DownloadsFolder()));
        _unpack = unpack ?? CableInstaller.Unpack;
        _publisher = publisher ?? CableInstaller.Publisher;
        _run = run ?? CableInstaller.RunAsync;
        _showFolder = showFolder ?? (folder => Shell.Open(folder));
        _pickZip = pickZip ?? PickZip;
        ActionCommand = new AsyncRelayCommand(ActAsync, () => ActionText.Length > 0);
        PickCommand = new AsyncRelayCommand(
            async () =>
            {
                if (_pickZip() is { } zip)
                {
                    await UseAsync(zip);
                }
            },
            () => _step != Step.Installing);
    }

    /// <summary>The setup was closed, so there may be a new device.</summary>
    public event EventHandler? Finished;

    public AsyncRelayCommand ActionCommand { get; }

    public AsyncRelayCommand PickCommand { get; }

    public string Text => _step switch
    {
        Step.Waiting => "Waiting for the ZIP in your Downloads folder. On the site, click the VB-CABLE download for Windows. Muted sees it when it is there.",
        Step.Ready => $"The setup is ready and signed by {_signedBy}. Windows asks for permission first. Then click Install Driver in the window that opens.",
        Step.NotSigned => "In the folder, right-click VBCABLE_Setup_x64 and choose Run as administrator. Then click Install Driver.",
        Step.Installing => "Click Install Driver in the VB-CABLE window, and close it when it is done.",
        Step.Installed => "Restart Windows if the cable is not found yet. After that Muted picks it by itself.",
        _ => "Your voice goes to your call app through a virtual cable. VB-CABLE is one, made by VB-Audio. It is free, and they ask for a donation if you like it."
    };

    /// <summary>The next thing to do, or empty while there is nothing to click.</summary>
    public string ActionText => _step switch
    {
        Step.Get => "Get VB-CABLE",
        Step.Ready => "Install",
        Step.NotSigned => "Open the folder",
        _ => string.Empty
    };

    public string Problem
    {
        get => _problem;
        private set => SetProperty(ref _problem, value);
    }

    internal async Task ActAsync()
    {
        switch (_step)
        {
            case Step.Get:
                _openSite();
                GoTo(Step.Waiting);
                _waitingSince = DateTime.UtcNow;
                _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                _timer.Tick += (_, _) => _ = LookAsync();
                _timer.Start();
                break;
            case Step.Ready:
                await InstallAsync();
                break;
            case Step.NotSigned:
                _showFolder(Path.GetDirectoryName(_setup) ?? string.Empty);
                break;
        }
    }

    /// <summary>Looks once whether the download is there.</summary>
    internal async Task LookAsync()
    {
        if (_looking || _step != Step.Waiting)
        {
            return;
        }

        _looking = true;
        try
        {
            if (await Task.Run(_findDownload) is { } zip)
            {
                await UseAsync(zip);
            }
            else if (DateTime.UtcNow - _waitingSince > Patience)
            {
                GoTo(Step.Get);
            }
        }
        finally
        {
            _looking = false;
        }
    }

    internal async Task UseAsync(string zip)
    {
        try
        {
            (_setup, var signedBy) = await Task.Run(() =>
            {
                var setup = _unpack(zip);
                return (setup, _publisher(setup));
            });
            _signedBy = signedBy ?? string.Empty;
            Problem = signedBy is null ? "Windows cannot tell who made this setup, so Muted does not start it for you." : string.Empty;
            GoTo(signedBy is null ? Step.NotSigned : Step.Ready);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _log.Write(exception, "Open the VB-CABLE package");
            Problem = "That file is not the VB-CABLE package, or it is damaged. Download it again.";
            GoTo(Step.Get);
        }
    }

    private async Task InstallAsync()
    {
        Problem = string.Empty;
        GoTo(Step.Installing);
        try
        {
            if (!await _run(_setup, _signedBy))
            {
                Problem = "Windows did not get your permission, so nothing was installed.";
                GoTo(Step.Ready);
                return;
            }

            GoTo(Step.Installed);
            Finished?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Install VB-CABLE");
            Problem = "The setup could not start. Download VB-CABLE again.";
            GoTo(Step.Get);
        }
    }

    private void GoTo(Step step)
    {
        _step = step;
        if (step != Step.Waiting)
        {
            _timer?.Stop();
            _timer = null;
        }

        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(ActionText));
        ActionCommand.RaiseCanExecuteChanged();
        PickCommand.RaiseCanExecuteChanged();
    }

    private static string? PickZip()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose the VB-CABLE package",
            Filter = "VB-CABLE package (*.zip)|*.zip",
            InitialDirectory = CableInstaller.DownloadsFolder()
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
