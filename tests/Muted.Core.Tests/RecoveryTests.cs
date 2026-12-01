using Muted.Core.Audio;
using Muted.Core.Support;

namespace Muted.Core.Tests;

public sealed class RecoveryTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(4, 16)]
    [InlineData(5, 30)]
    [InlineData(6, 30)]
    public void FirstAttemptsComeQuicklyThenSettle(int attempt, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), RecoveryBackoff.Delay(attempt));
    }

    [Fact]
    public void ThereIsNoLastAttempt()
    {
        // A microphone that comes back after hours still has to be picked up, so the
        // wait never grows past the steady pace and never overflows.
        foreach (var attempt in new[] { 31, 32, 64, 10_000, int.MaxValue })
        {
            Assert.Equal(TimeSpan.FromSeconds(RecoveryBackoff.SteadySeconds), RecoveryBackoff.Delay(attempt));
        }
    }

    [Fact]
    public void NegativeAttemptCountsAsTheFirst()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), RecoveryBackoff.Delay(-3));
    }

    [Fact]
    public void OneErrorIsNotABurst()
    {
        var burst = new ErrorBurst(limit: 3, window: TimeSpan.FromSeconds(30));
        Assert.False(burst.Register(0));
        Assert.False(burst.IsOver);
    }

    [Fact]
    public void ThreeErrorsInTheWindowAreABurst()
    {
        var burst = new ErrorBurst(limit: 3, window: TimeSpan.FromSeconds(30));
        Assert.False(burst.Register(0));
        Assert.False(burst.Register(10_000));
        Assert.True(burst.Register(20_000));
        Assert.True(burst.IsOver);
    }

    [Fact]
    public void ErrorsSpreadOverTimeNeverAddUp()
    {
        var burst = new ErrorBurst(limit: 3, window: TimeSpan.FromSeconds(30));
        for (var minute = 0; minute < 100; minute++)
        {
            Assert.False(burst.Register(minute * 60_000L));
        }
    }
}
