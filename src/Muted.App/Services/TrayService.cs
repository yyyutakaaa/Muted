using System.Drawing;
using System.IO;
using Muted.Core.Audio;
using Muted.Core.Settings;

namespace Muted.App.Services;

internal sealed class TrayService : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private readonly System.Windows.Forms.ToolStripMenuItem _toggleItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _muteItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _suppressionItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _monitorItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _compactItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _profilesItem;
    private readonly System.Windows.Forms.ToolStripMenuItem _modeItem;
    private readonly Icon _appIcon;
    private readonly Icon _speakingIcon = CreateStatusIcon(Color.MediumSeaGreen);
    private readonly Icon _mutedIcon = CreateStatusIcon(Color.IndianRed);
    private readonly Icon _stoppedIcon = CreateStatusIcon(Color.Gray);
    private readonly Icon _errorIcon = CreateStatusIcon(Color.DarkOrange);
    private string? _profileMenuKey;

    public TrayService()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        var openItem = menu.Items.Add("Open Muted");
        openItem.Font = new Font(openItem.Font, FontStyle.Bold);
        openItem.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        _toggleItem = new System.Windows.Forms.ToolStripMenuItem("Start");
        _toggleItem.Click += (_, _) => ToggleRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_toggleItem);

        _muteItem = new System.Windows.Forms.ToolStripMenuItem("Mute microphone");
        _muteItem.Click += (_, _) => MuteRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_muteItem);

        _suppressionItem = new System.Windows.Forms.ToolStripMenuItem("Noise removal");
        _suppressionItem.Click += (_, _) => SuppressionToggleRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_suppressionItem);

        _monitorItem = new System.Windows.Forms.ToolStripMenuItem("Hear yourself");
        _monitorItem.Click += (_, _) => MonitorToggleRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_monitorItem);

        _modeItem = new System.Windows.Forms.ToolStripMenuItem("Quality");
        foreach (var mode in Enum.GetValues<SoundMode>())
        {
            var item = new System.Windows.Forms.ToolStripMenuItem(mode.ToString()) { Tag = mode };
            item.Click += (_, _) => ModeRequested?.Invoke(this, mode);
            _modeItem.DropDownItems.Add(item);
        }

        menu.Items.Add(_modeItem);

        _profilesItem = new System.Windows.Forms.ToolStripMenuItem("Profiles");
        menu.Items.Add(_profilesItem);

        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        _compactItem = new System.Windows.Forms.ToolStripMenuItem("Small window");
        _compactItem.Click += (_, _) => CompactToggleRequested?.Invoke(this, EventArgs.Empty);
        menu.Items.Add(_compactItem);

        var diagnosticsItem = menu.Items.Add("Check my setup");
        diagnosticsItem.Click += (_, _) => DiagnosticsRequested?.Invoke(this, EventArgs.Empty);

        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        var exitItem = menu.Items.Add("Quit");
        exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        _appIcon = LoadAppIcon();
        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "Muted",
            Icon = _appIcon,
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ToggleRequested;

    public event EventHandler? MuteRequested;

    public event EventHandler? SuppressionToggleRequested;

    public event EventHandler? MonitorToggleRequested;

    public event EventHandler? CompactToggleRequested;

    public event EventHandler<ProfileRequestedEventArgs>? ProfileRequested;

    public event EventHandler<SoundMode>? ModeRequested;

    public event EventHandler? DiagnosticsRequested;

    public event EventHandler? ExitRequested;

    public void UpdateState(TrayState state)
    {
        _notifyIcon.Icon = state.EngineState == AudioEngineState.Faulted ? _errorIcon
            : state.EngineState != AudioEngineState.Running ? _stoppedIcon
            : state.IsMuted ? _mutedIcon : state.Speaking ? _speakingIcon : _appIcon;
        var isBusy = state.EngineState is AudioEngineState.Starting or AudioEngineState.Stopping;
        _toggleItem.Enabled = !isBusy;
        _toggleItem.Text = state.EngineState switch
        {
            AudioEngineState.Starting => "Starting",
            AudioEngineState.Stopping => "Stopping",
            AudioEngineState.Running => "Stop",
            _ => "Start"
        };

        _muteItem.Enabled = state.EngineState == AudioEngineState.Running;
        _muteItem.Checked = state.IsMuted;
        _muteItem.Text = state.IsMuted ? "Unmute microphone" : "Mute microphone";
        _suppressionItem.Enabled = !isBusy;
        _suppressionItem.Checked = state.SuppressionEnabled;
        _monitorItem.Checked = state.MonitorEnabled;
        _compactItem.Checked = state.CompactMode;
        foreach (System.Windows.Forms.ToolStripMenuItem item in _modeItem.DropDownItems)
        {
            item.Checked = Equals(item.Tag, state.Mode);
        }

        UpdateProfiles(state.Profiles, state.ActiveProfileId, isBusy);

        _notifyIcon.Text = Truncate(state.EngineState switch
        {
            AudioEngineState.Starting => "Muted is starting",
            AudioEngineState.Stopping => "Muted is stopping",
            AudioEngineState.Running when state.IsMuted => "Your microphone is muted",
            AudioEngineState.Running => $"Muted is on: {state.Mode}, {state.ActiveProfileName}",
            AudioEngineState.Faulted => "Muted has a sound problem",
            _ => "Muted is off"
        });
    }

    private void UpdateProfiles(
        IReadOnlyList<AudioProfile> profiles,
        string? activeProfileId,
        bool isBusy)
    {
        var key = $"{isBusy}|{activeProfileId}|" + string.Join("|", profiles.Select(p => p.Id + ":" + p.Name));
        if (_profileMenuKey == key) return;
        _profileMenuKey = key;
        while (_profilesItem.DropDownItems.Count > 0)
        {
            var item = _profilesItem.DropDownItems[0];
            _profilesItem.DropDownItems.RemoveAt(0);
            item.Dispose();
        }
        _profilesItem.Enabled = profiles.Count > 0 && !isBusy;
        foreach (var profile in profiles)
        {
            var item = new System.Windows.Forms.ToolStripMenuItem(profile.Name)
            {
                Checked = string.Equals(profile.Id, activeProfileId, StringComparison.OrdinalIgnoreCase)
            };
            var profileId = profile.Id;
            item.Click += (_, _) =>
                ProfileRequested?.Invoke(this, new ProfileRequestedEventArgs(profileId));
            _profilesItem.DropDownItems.Add(item);
        }
    }

    public void ShowBalloon(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(3_000);
    }

    // Windows silently drops a NotifyIcon tooltip longer than 63 characters.
    private static string Truncate(string text) => text.Length <= 63 ? text : text[..60] + "…";

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _appIcon.Dispose();
        _speakingIcon.Dispose();
        _mutedIcon.Dispose();
        _stoppedIcon.Dispose();
        _errorIcon.Dispose();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    private static Icon CreateStatusIcon(Color color)
    {
        using var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(color);
        graphics.FillEllipse(brush, 3, 3, 26, 26);
        using var pen = new Pen(Color.White, 3);
        graphics.DrawLine(pen, 16, 9, 16, 23);
        var handle = bitmap.GetHicon();
        try { return (Icon)Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }

    private static Icon LoadAppIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "icon.ico");
        return File.Exists(iconPath)
            ? new Icon(iconPath, 64, 64)
            : (Icon)SystemIcons.Information.Clone();
    }
}

internal sealed record TrayState(
    AudioEngineState EngineState,
    bool IsMuted,
    bool SuppressionEnabled,
    bool MonitorEnabled,
    bool CompactMode,
    SoundMode Mode,
    string ActiveProfileName,
    string? ActiveProfileId,
    IReadOnlyList<AudioProfile> Profiles,
    bool Speaking = false);

internal sealed class ProfileRequestedEventArgs(string profileId) : EventArgs
{
    public string ProfileId { get; } = profileId;
}
