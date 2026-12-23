using Muted.Audio.Windows.Engine;

namespace Muted.Audio.Windows.Tests;

public sealed class AudioThreadPriorityTests
{
    private static bool AskOnNewThread(int times)
    {
        var results = new List<bool>();
        var thread = new Thread(() =>
        {
            for (var index = 0; index < times; index++)
            {
                results.Add(AudioThreadPriority.Raise());
            }
        });
        thread.Start();
        thread.Join();
        Assert.Single(results.Distinct());
        return results[0];
    }

    /// <summary>Windows counts every registration; asking again on the same thread must be free.</summary>
    [Fact]
    public void AThreadCanAskAgainWithoutRegisteringTwice()
    {
        var before = AudioThreadPriority.Registrations;
        var raised = AskOnNewThread(3);
        Assert.Equal(before + (raised ? 1 : 0), AudioThreadPriority.Registrations);
    }

    [Fact]
    public void WindowsTreatsItAsAnAudioThread()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.False(AskOnNewThread(1));
            return;
        }

        Assert.True(AskOnNewThread(1));
    }
}
