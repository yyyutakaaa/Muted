using Muted.Core.Settings;
using Muted.Core.Support;

namespace Muted.Core.Tests;

public sealed class HotkeyTrackerTests
{
    private const int TalkKey = 0x14;
    private const int MuteKey = 0x77;
    private const int ControlKey = 0x11;

    private readonly HashSet<int> _down = [];

    private static HotkeyBinding Binding(HotkeyAction action, int key, HotkeyModifiers modifiers = HotkeyModifiers.None) =>
        new() { Action = action, VirtualKey = key, Modifiers = modifiers, Enabled = true };

    private HotkeyTracker Tracker(params HotkeyBinding[] bindings)
    {
        var tracker = new HotkeyTracker(_down.Contains);
        Assert.Empty(tracker.SetBindings(bindings));
        return tracker;
    }

    private static HotkeyChange Pressed(HotkeyAction action) => new(action, true);

    private static HotkeyChange Released(HotkeyAction action) => new(action, false);

    [Fact]
    public void HoldKey_ReportsPressOnceAndRelease()
    {
        var tracker = Tracker(Binding(HotkeyAction.PushToTalk, TalkKey));

        Assert.Equal([Pressed(HotkeyAction.PushToTalk)], tracker.KeyChanged(TalkKey, isDown: true));
        Assert.Empty(tracker.KeyChanged(TalkKey, isDown: true));
        Assert.Equal([Released(HotkeyAction.PushToTalk)], tracker.KeyChanged(TalkKey, isDown: false));
        Assert.Empty(tracker.KeyChanged(TalkKey, isDown: false));
    }

    [Fact]
    public void ToggleKey_ReportsOnlyThePress()
    {
        var tracker = Tracker(Binding(HotkeyAction.ToggleMute, MuteKey));

        Assert.Equal([Pressed(HotkeyAction.ToggleMute)], tracker.KeyChanged(MuteKey, isDown: true));
        Assert.Empty(tracker.KeyChanged(MuteKey, isDown: false));
    }

    [Fact]
    public void Modifiers_HaveToBeDownWithTheKey()
    {
        var tracker = Tracker(Binding(HotkeyAction.ToggleMute, MuteKey, HotkeyModifiers.Control));

        Assert.Empty(tracker.KeyChanged(MuteKey, isDown: true));
        tracker.KeyChanged(MuteKey, isDown: false);
        _down.Add(ControlKey);
        Assert.Equal([Pressed(HotkeyAction.ToggleMute)], tracker.KeyChanged(MuteKey, isDown: true));
    }

    [Fact]
    public void PushToTalk_ClosesWhenWindowsNeverReportsTheRelease()
    {
        var tracker = Tracker(Binding(HotkeyAction.PushToTalk, TalkKey));
        tracker.KeyChanged(TalkKey, isDown: true);
        _down.Add(TalkKey);
        Assert.True(tracker.IsTalkKeyHeld);
        Assert.Empty(tracker.CheckTalkKey());

        // Win+L or a UAC prompt took the keyboard, and the key came up over there.
        _down.Remove(TalkKey);

        Assert.Equal([Released(HotkeyAction.PushToTalk)], tracker.CheckTalkKey());
        Assert.False(tracker.IsTalkKeyHeld);
        Assert.Empty(tracker.CheckTalkKey());
        Assert.Equal([Pressed(HotkeyAction.PushToTalk)], tracker.KeyChanged(TalkKey, isDown: true));
    }

    [Fact]
    public void PushToTalk_StaysOpenForAKeyThatAnotherProgramSwallows()
    {
        // A remapping tool can keep the key from Windows, which then never shows it as
        // down. That is no proof that it was let go.
        var tracker = Tracker(Binding(HotkeyAction.PushToTalk, TalkKey));
        tracker.KeyChanged(TalkKey, isDown: true);

        Assert.Empty(tracker.CheckTalkKey());
        Assert.Empty(tracker.CheckTalkKey());
        Assert.Equal([Released(HotkeyAction.PushToTalk)], tracker.KeyChanged(TalkKey, isDown: false));
    }

    [Fact]
    public void PushToMute_NeverOpensTheMicrophoneOnAGuess()
    {
        var tracker = Tracker(Binding(HotkeyAction.PushToMute, MuteKey));
        tracker.KeyChanged(MuteKey, isDown: true);
        _down.Add(MuteKey);
        tracker.CheckTalkKey();
        _down.Remove(MuteKey);

        Assert.False(tracker.IsTalkKeyHeld);
        Assert.Empty(tracker.CheckTalkKey());
        Assert.Equal([Released(HotkeyAction.PushToMute)], tracker.KeyChanged(MuteKey, isDown: false));
    }

    [Fact]
    public void NewBindings_LetGoOfAKeyThatWasHeld()
    {
        var tracker = Tracker(Binding(HotkeyAction.PushToTalk, TalkKey), Binding(HotkeyAction.ToggleMute, MuteKey));
        tracker.KeyChanged(TalkKey, isDown: true);
        tracker.KeyChanged(MuteKey, isDown: true);

        Assert.Equal(
            [Released(HotkeyAction.PushToTalk)],
            tracker.SetBindings([Binding(HotkeyAction.PushToTalk, MuteKey)]));
        Assert.Empty(tracker.KeyChanged(TalkKey, isDown: false));
    }
}
