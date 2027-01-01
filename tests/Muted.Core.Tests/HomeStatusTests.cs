using Muted.Core.Support;

namespace Muted.Core.Tests;

/// <summary>The biggest words on the home screen have to be true.</summary>
public sealed class HomeStatusTests
{
    private static readonly HomeState Running = new(IsRunning: true, IsReady: true, RemovesNoise: true);

    [Fact]
    public void Running_CleansTheMicrophone()
    {
        Assert.Equal("Live", HomeStatus.Headline(Running));
        Assert.Equal("", HomeStatus.Detail(Running));
    }

    [Fact]
    public void Running_WithNoiseRemovalOffNeverClaimsToClean()
    {
        var state = Running with { RemovesNoise = false };

        Assert.Equal("Filter off", HomeStatus.Headline(state));
        Assert.Equal("Your microphone goes out as it is", HomeStatus.Detail(state));
    }

    [Fact]
    public void Muted_WinsOverNoiseRemoval()
    {
        var state = Running with { IsMuted = true, RemovesNoise = false };

        Assert.Equal("Muted", HomeStatus.Headline(state));
        Assert.Equal("Nobody hears you", HomeStatus.Detail(state));
    }

    [Fact]
    public void Muted_ByPushToTalkSaysWhatToDo()
    {
        var state = Running with { IsMuted = true, WaitsForPushToTalk = true };

        Assert.Equal("Push to talk", HomeStatus.Headline(state));
        Assert.Equal("Hold your push-to-talk key to talk", HomeStatus.Detail(state));
    }

    [Fact]
    public void Reconnecting_SaysThatMuteStays()
    {
        var state = new HomeState(IsRecovering: true, IsReady: true, RemovesNoise: true);

        Assert.Equal("Reconnecting…", HomeStatus.Headline(state));
        Assert.Equal("Waiting for your microphone", HomeStatus.Detail(state));
        Assert.Equal("Waiting for your microphone. You stay muted.", HomeStatus.Detail(state with { IsMuted = true }));
    }

    [Fact]
    public void Stopped_SaysWhatIsMissing()
    {
        Assert.Equal("Stopped", HomeStatus.Headline(new HomeState(IsReady: true)));
        Assert.Equal("Not set up yet", HomeStatus.Headline(new HomeState()));
        Assert.Equal("Couldn't start", HomeStatus.Headline(new HomeState(IsReady: true, HasError: true)));
        Assert.Equal("Starting…", HomeStatus.Headline(new HomeState(IsReady: true, IsBusy: true, BusyText: "Starting…")));
        Assert.Equal("Your call app hears nothing", HomeStatus.Detail(new HomeState(IsReady: true)));
        Assert.Equal("", HomeStatus.Detail(new HomeState()));
        Assert.Equal("", HomeStatus.Detail(new HomeState(IsReady: true, HasError: true)));
        Assert.Equal("", HomeStatus.Detail(new HomeState(IsReady: true, IsBusy: true)));
    }

    [Fact]
    public void Running_IsOnlyLiveWhenAnAppListens()
    {
        Assert.Equal("Live", HomeStatus.Headline(Running with { Listeners = ["Discord"] }));
        Assert.Equal("No app listening", HomeStatus.Headline(Running with { Listeners = [] }));
        Assert.Equal("Muted", HomeStatus.Headline(Running with { Listeners = [], IsMuted = true }));
        Assert.Equal("Filter off", HomeStatus.Headline(Running with { Listeners = [], RemovesNoise = false }));
    }

    [Fact]
    public void Running_SaysWhichAppListens()
    {
        Assert.Equal("No app is listening yet", HomeStatus.Detail(Running with { Listeners = [] }));
        Assert.Equal("Discord is listening", HomeStatus.Detail(Running with { Listeners = ["Discord"] }));
        Assert.Equal("Discord and Teams are listening", HomeStatus.Detail(Running with { Listeners = ["Discord", "Teams"] }));
        Assert.Equal("Discord, Teams and 2 more are listening", HomeStatus.Detail(Running with { Listeners = ["Discord", "Teams", "OBS", "Zoom"] }));
    }

    [Fact]
    public void Muted_DoesNotSayThatAnAppHearsYou() =>
        Assert.Equal("Nobody hears you", HomeStatus.Detail(Running with { IsMuted = true, Listeners = ["Discord"] }));

    [Fact]
    public void OnlyARunningAppWithNoListenersOffersHelp()
    {
        Assert.True(HomeStatus.OffersListeningHelp(Running with { Listeners = [] }));
        Assert.False(HomeStatus.OffersListeningHelp(Running));
        Assert.False(HomeStatus.OffersListeningHelp(Running with { Listeners = ["Discord"] }));
        Assert.False(HomeStatus.OffersListeningHelp(Running with { Listeners = [], IsMuted = true }));
        Assert.False(HomeStatus.OffersListeningHelp(new HomeState(IsReady: true, Listeners: [])));
    }
}
