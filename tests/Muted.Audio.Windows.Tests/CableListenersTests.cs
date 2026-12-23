using Muted.Audio.Windows.Devices;

namespace Muted.Audio.Windows.Tests;

/// <summary>Which apps record from the cable: finding the cable's other side and naming the apps.</summary>
public sealed class CableListenersTests
{
    private static readonly (string Id, string Interface)[] Recording =
    [
        ("mic", "USB Audio Device"),
        ("cable-output", "VB-Audio Virtual Cable"),
        ("vm-1", "VB-Audio Voicemeeter VAIO"),
        ("vm-2", "VB-Audio Voicemeeter VAIO")
    ];

    [Fact]
    public void TheOtherSideOfACableHasTheSameDriverName() =>
        Assert.Equal(["cable-output"], CableListeners.RecordingSides("VB-Audio Virtual Cable", Recording));

    [Fact]
    public void ACableCanHaveMoreThanOneRecordingSide() =>
        Assert.Equal(["vm-1", "vm-2"], CableListeners.RecordingSides("vb-audio voicemeeter vaio", Recording));

    [Fact]
    public void WithoutANameNothingMatches() =>
        Assert.Empty(CableListeners.RecordingSides("", [("x", "")]));

    [Fact]
    public void AppsGetTheNameWindowsShows()
    {
        Assert.Equal("Google Chrome", CableListeners.AppName("Google Chrome", "chrome"));
        Assert.Equal("Discord", CableListeners.AppName("  ", "Discord"));
        Assert.Equal("Discord", CableListeners.AppName("Discord.exe", "Discord"));
        Assert.Equal("obs64", CableListeners.AppName(null, "obs64"));
    }

    [Fact]
    public void AnAppWithSeveralStreamsIsNamedOnce() =>
        Assert.Equal(["Discord", "Zoom"], CableListeners.Names(["Zoom", "Discord", "discord", "", "Zoom"]));
}
