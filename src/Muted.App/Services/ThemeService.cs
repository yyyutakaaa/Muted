using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Muted.Core.Settings;

using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Colors = System.Windows.Media.Colors;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using SystemColors = System.Windows.SystemColors;

namespace Muted.App.Services;

/// <summary>
/// Swaps the shared brushes in <see cref="Application.Resources"/> for the palette the
/// current theme asks for. The XAML reaches them through DynamicResource, so a swap
/// reaches every control that is already on screen.
/// </summary>
/// <remarks>
/// The brushes have to be replaced rather than repainted in place: WPF freezes a
/// brush the moment a Style that uses it as a setter value is sealed, and a frozen
/// brush cannot change colour again, which is what used to leave the light theme
/// looking like it did nothing at all.
/// <para>
/// The page and its controls are plain greys. Violet is your voice and nothing else, and
/// only a genuine warning or failure adds amber or red.
/// </para>
/// </remarks>
internal sealed class ThemeService : IDisposable
{
    private static readonly Palette Dark = new(
        Page: "#161718",
        Raised: "#1E2022",
        Hover: "#26292B",
        Line: "#33363A",
        Outline: "#7E848A",
        Text: "#ECEDEE",
        Second: "#A9AEB3",
        Voice: "#A78BFA",
        Noise: "#666B70",
        Warning: "#E8B23A",
        Error: "#F0616D");

    // Text is at least 7:1 against the page, and every outline at least 3:1.
    private static readonly Palette Light = new(
        Page: "#F2F3F4",
        Raised: "#FFFFFF",
        Hover: "#E6E8EA",
        Line: "#D3D6D9",
        Outline: "#767B80",
        Text: "#17191B",
        Second: "#53585D",
        Voice: "#5B2BC4",
        Noise: "#7C8288",
        Warning: "#8A5A00",
        Error: "#B3263A");

    private readonly ResourceDictionary _resources;
    private readonly Dispatcher _dispatcher;
    private AppTheme _theme = AppTheme.System;
    private bool _useSystemAccent;
    private Palette? _applied;
    private Color _appliedAccent;
    private bool _disposed;

    public ThemeService(ResourceDictionary resources, Dispatcher dispatcher)
    {
        _resources = resources;
        _dispatcher = dispatcher;

        // Windows announces a light/dark switch and an accent change through the same
        // event, so "Follow Windows" keeps following after startup instead of only at it.
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>
    /// Raised on the UI thread once the resource dictionary holds the new palette.
    /// DynamicResource carries the swap into the visual tree by itself; this is for
    /// the few things Windows draws for us, such as the title bar.
    /// </summary>
    public event EventHandler? Changed;

    public void Apply(AppTheme theme, bool useSystemAccent)
    {
        _theme = theme;
        _useSystemAccent = useSystemAccent;
        ApplyCore();
    }

    public static bool SystemPrefersLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    private void ApplyCore()
    {
        var dark = _theme switch
        {
            AppTheme.Light => false,
            AppTheme.Dark => true,
            _ => !SystemPrefersLight()
        };

        // With a contrast theme of Windows on, every colour comes from that theme.
        var contrast = SystemParameters.HighContrast;
        var palette = contrast ? FromContrastTheme() : dark ? Dark : Light;
        var accent = Parse(palette.Voice);
        if (_useSystemAccent && !contrast && TryReadSystemAccent(out var systemAccent))
        {
            accent = MakeReadable(systemAccent, Parse(palette.Page));
        }

        // Windows repeats its notification several times per change, and every swap
        // costs the controls a redraw, so identical work is skipped.
        var moved = _applied != palette || _appliedAccent != accent;
        if (!moved)
        {
            // Still worth telling: Windows may have drawn the title bar again.
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        _applied = palette;
        _appliedAccent = accent;

        SetBrush("PageBrush", palette.Page);
        SetBrush("RaisedBrush", palette.Raised);
        SetBrush("HoverBrush", palette.Hover);
        SetBrush("LineBrush", palette.Line);
        SetBrush("OutlineBrush", palette.Outline);
        SetBrush("TextBrush", palette.Text);
        SetBrush("SecondBrush", palette.Second);
        SetBrush("NoiseBrush", palette.Noise);
        SetBrush("WarningBrush", palette.Warning);
        SetBrush("ErrorBrush", palette.Error);
        SetColor("VoiceBrush", accent);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs eventArgs)
    {
        if (eventArgs.Category is not (UserPreferenceCategory.General
            or UserPreferenceCategory.Color
            or UserPreferenceCategory.VisualStyle))
        {
            return;
        }

        // Windows raises this on its own thread, and the brushes belong to the UI one.
        _ = _dispatcher.BeginInvoke(() =>
        {
            if (!_disposed)
            {
                ApplyCore();
            }
        });
    }

    private static bool TryReadSystemAccent(out Color color)
    {
        color = default;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is not int stored)
            {
                return false;
            }

            // DWM stores the accent as ABGR.
            var value = unchecked((uint)stored);
            color = Color.FromRgb(
                (byte)(value & 0xFF),
                (byte)((value >> 8) & 0xFF),
                (byte)((value >> 16) & 0xFF));
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Mixes a colour towards white or black until it stands out from the page, 3:1 or more.</summary>
    internal static Color MakeReadable(Color color, Color page)
    {
        var target = Contrast(Colors.White, page) > Contrast(Colors.Black, page) ? Colors.White : Colors.Black;
        var readable = color;
        for (var amount = 0.1f; Contrast(readable, page) < 3 && amount <= 1; amount += 0.1f)
        {
            readable = Blend(color, target, amount);
        }

        return readable;
    }

    /// <summary>The WCAG contrast between two colours, from 1 to 21.</summary>
    internal static double Contrast(Color first, Color second)
    {
        var (light, dark) = (Luminance(first), Luminance(second));
        return (Math.Max(light, dark) + 0.05) / (Math.Min(light, dark) + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255d;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));
    }

    private static Palette FromContrastTheme()
    {
        var page = SystemColors.WindowColor.ToString();
        var text = SystemColors.WindowTextColor.ToString();
        return new Palette(
            Page: page,
            Raised: page,
            Hover: page,
            Line: text,
            Outline: text,
            Text: text,
            Second: text,
            Voice: SystemColors.HighlightColor.ToString(),
            Noise: SystemColors.GrayTextColor.ToString(),
            Warning: text,
            Error: text);
    }

    private static Color Blend(Color from, Color to, float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);
        return Color.FromRgb(
            (byte)(from.R + ((to.R - from.R) * amount)),
            (byte)(from.G + ((to.G - from.G) * amount)),
            (byte)(from.B + ((to.B - from.B) * amount)));
    }

    private void SetBrush(string key, string hex) => SetColor(key, Parse(hex));

    private void SetColor(string key, Color color)
    {
        if (_resources[key] is SolidColorBrush brush && brush.Color == color)
        {
            return;
        }

        var replacement = new SolidColorBrush(color);
        replacement.Freeze();
        _resources[key] = replacement;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private sealed record Palette(
        string Page,
        string Raised,
        string Hover,
        string Line,
        string Outline,
        string Text,
        string Second,
        string Voice,
        string Noise,
        string Warning,
        string Error);
}
