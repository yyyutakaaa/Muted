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

    // Drawn to show on a light and on a dark taskbar. Talking lights the circles up.
    private readonly Icon _listeningIcon = CreateCircles(Color.FromArgb(0x7F, 0xA9, 0xDB), Color.FromArgb(0xE3, 0xA1, 0x91), Color.FromArgb(0x7A, 0x6E, 0x9C), 9);
    private readonly Icon _speakingIcon = CreateCircles(Color.FromArgb(0x5B, 0x93, 0xD6), Color.FromArgb(0xE8, 0x83, 0x6B), Color.FromArgb(0x54, 0x43, 0x7F), 10.5f);
    private readonly Icon _mutedIcon = CreateBroken(Color.FromArgb(0x5B, 0x93, 0xD6), Color.FromArgb(0xE8, 0x83, 0x6B), Color.FromArgb(0x54, 0x43, 0x7F), 10);
    private readonly Icon _stoppedIcon = CreateRings(Color.FromArgb(0x85, 0x82, 0x96));
    private readonly Icon _errorIcon = CreateRings(Color.FromArgb(0xD9, 0x8A, 0x1E));
    private string? _profileMenuKey;

    /// <param name="isMinimal">Minimal mode: the menu has no profiles and no Hear yourself, and Meeting is grey.</param>
    public TrayService(bool isMinimal)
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
        _monitorItem.Visible = !isMinimal;
        menu.Items.Add(_monitorItem);

        _modeItem = new System.Windows.Forms.ToolStripMenuItem("Quality");
        foreach (var mode in Enum.GetValues<SoundMode>())
        {
            var item = new System.Windows.Forms.ToolStripMenuItem(mode.ToString()) { Tag = mode };
            item.Click += (_, _) => ModeRequested?.Invoke(this, mode);
            if (isMinimal && mode == SoundMode.Meeting)
            {
                item.Enabled = false;
                item.ToolTipText = "Meeting doesn't work in Minimal mode";
            }

            _modeItem.DropDownItems.Add(item);
        }

        menu.Items.Add(_modeItem);

        _profilesItem = new System.Windows.Forms.ToolStripMenuItem("Profiles");
        _profilesItem.Visible = !isMinimal;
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
            : state.IsMuted ? _mutedIcon : state.Speaking ? _speakingIcon : _listeningIcon;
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
        _listeningIcon.Dispose();
        _speakingIcon.Dispose();
        _mutedIcon.Dispose();
        _stoppedIcon.Dispose();
        _errorIcon.Dispose();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    /// <summary>The circles of Home: the microphone, what goes out, and Muted in between.</summary>
    private static Icon CreateCircles(Color microphone, Color sent, Color overlap, float radius) => Draw(graphics =>
    {
        using var left = new System.Drawing.Drawing2D.GraphicsPath();
        left.AddEllipse(Around(radius, radius));
        using var right = new System.Drawing.Drawing2D.GraphicsPath();
        right.AddEllipse(Around(32 - radius, radius));
        using var microphoneBrush = new SolidBrush(microphone);
        using var sentBrush = new SolidBrush(sent);
        using var overlapBrush = new SolidBrush(overlap);
        graphics.FillPath(microphoneBrush, left);
        graphics.FillPath(sentBrush, right);

        // Drawn as a shape of its own, because a clip has ragged edges.
        using var lens = new System.Drawing.Drawing2D.GraphicsPath();
        var half = 16 - radius;
        var angle = (float)(Math.Acos(half / radius) * 180 / Math.PI);
        lens.AddArc(Around(radius, radius), -angle, 2 * angle);
        lens.AddArc(Around(32 - radius, radius), 180 - angle, 2 * angle);
        lens.CloseFigure();
        graphics.FillPath(overlapBrush, lens);
    });

    /// <summary>The circles with a crack through the right one: nobody hears you.</summary>
    private static Icon CreateBroken(Color microphone, Color sent, Color overlap, float radius) => Draw(graphics =>
    {
        // Large first and then made smaller, because what is cut out here has ragged edges.
        const int Scale = 8;
        const float Crack = 3.4f;
        using var large = new Bitmap(32 * Scale, 32 * Scale);
        using var drawing = Graphics.FromImage(large);
        drawing.ScaleTransform(Scale, Scale);
        using var left = new System.Drawing.Drawing2D.GraphicsPath();
        left.AddEllipse(Around(radius, radius));
        using var right = new System.Drawing.Drawing2D.GraphicsPath();
        right.AddEllipse(Around(32 - radius, radius));
        using var microphoneBrush = new SolidBrush(microphone);
        using var sentBrush = new SolidBrush(sent);
        using var overlapBrush = new SolidBrush(overlap);
        using var crack = new System.Drawing.Drawing2D.GraphicsPath();
        var (middle, edge) = (32 - radius, Crack / 2 * 0.7071f);
        crack.AddPolygon([
            new PointF(middle - 16 - edge, 32 - edge), new PointF(middle + 16 - edge, -edge),
            new PointF(middle + 16 + edge, edge), new PointF(middle - 16 + edge, 32 + edge)]);

        drawing.FillPath(microphoneBrush, left);
        drawing.SetClip(crack, System.Drawing.Drawing2D.CombineMode.Exclude);
        drawing.FillPath(sentBrush, right);
        drawing.SetClip(left, System.Drawing.Drawing2D.CombineMode.Intersect);
        drawing.FillPath(overlapBrush, right);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(large, new Rectangle(0, 0, 32, 32));
    });

    /// <summary>Two empty rings next to each other: nothing goes through Muted.</summary>
    private static Icon CreateRings(Color color) => Draw(graphics =>
    {
        using var pen = new Pen(color, 2.5f);
        graphics.DrawEllipse(pen, Around(8, 6.5f));
        graphics.DrawEllipse(pen, Around(24, 6.5f));
    });

    private static RectangleF Around(float centre, float radius) =>
        new(centre - radius, 16 - radius, 2 * radius, 2 * radius);

    private static Icon Draw(Action<Graphics> draw)
    {
        using var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        draw(graphics);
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
