using Muted.Core.Support;

namespace Muted.Core.Tests;

/// <summary>The biggest words on the home screen have to be true.</summary>
public sealed class HomeStatusTests
{
    private static readonly HomeState Running = new(IsRunning: true, IsReady: true, RemovesNoise: true);

    [Fact]
    public void Running_CleansTheMicrophone()
    {
        Assert.Equal("Cleaning your mic", HomeStatus.Headline(Running));
        Assert.Equal("", HomeStatus.Detail(Running));
    }

    [Fact]
    public void Running_WithNoiseRemovalOffNeverClaimsToClean()
    {
        var state = Running with { RemovesNoise = false };

        Assert.Equal("Noise removal is off", HomeStatus.Headline(state));
        Assert.Equal("Your microphone goes out as it is", HomeStatus.Detail(state));
    }

    [Fact]
    public void Muted_WinsOverNoiseRemoval()
    {
        var state = Running with { IsMuted = true, RemovesNoise = false };

        Assert.Equal("Your mic is muted", HomeStatus.Headline(state));
        Assert.Equal("Nobody hears you", HomeStatus.Detail(state));
    }

    [Fact]
    public void Muted_ByPushToTalkSaysWhatToDo()
    {
        var state = Running with { IsMuted = true, WaitsForPushToTalk = true };

        Assert.Equal("Your mic is muted", HomeStatus.Headline(state));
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
        Assert.Equal("Choose your devices", HomeStatus.Headline(new HomeState()));
        Assert.Equal("Couldn't start", HomeStatus.Headline(new HomeState(IsReady: true, HasError: true)));
        Assert.Equal("Starting…", HomeStatus.Headline(new HomeState(IsReady: true, IsBusy: true, BusyText: "Starting…")));
        Assert.Equal("", HomeStatus.Detail(new HomeState(IsReady: true)));
    }
}
