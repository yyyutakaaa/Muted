using Muted.Core.Dsp;

namespace Muted.Core.Tests;

/// <summary>
/// The speaker sound has to reach the echo canceller before its own echo does, so what
/// counts here is how far the queue runs behind the microphone.
/// </summary>
public sealed class EchoReferenceQueueTests
{
    private const int FrameSize = EchoReferenceQueue.FrameSize;

    /// <summary>Frame <paramref name="number"/> of a reference in which every sample is its frame number.</summary>
    private static float[] Frame(int number) => Enumerable.Repeat((float)number, FrameSize).ToArray();

    private static float Read(EchoReferenceQueue queue, int microphoneBacklog = 0)
    {
        var frame = Enumerable.Repeat(-1f, FrameSize).ToArray();
        queue.Read(frame, microphoneBacklog);
        Assert.All(frame, sample => Assert.Equal(frame[0], sample));
        return frame[0];
    }

    [Fact]
    public void NothingPlaying_GivesSilence()
    {
        Assert.Equal(0f, Read(new EchoReferenceQueue()));
    }

    [Fact]
    public void InStep_GivesEveryFrameAtOnce()
    {
        var queue = new EchoReferenceQueue();
        for (var number = 1; number <= 50; number++)
        {
            queue.Write(Frame(number));
            Assert.Equal(number, Read(queue));
        }
    }

    [Fact]
    public void ALump_DoesNotLeaveTheReferenceBehind()
    {
        var queue = new EchoReferenceQueue();
        for (var number = 1; number <= 5; number++)
        {
            Assert.Equal(0f, Read(queue));
        }

        // Five frames in one go, 50 ms late. From here on they arrive in step again.
        for (var number = 1; number <= 5; number++)
        {
            queue.Write(Frame(number));
        }

        var last = Read(queue);
        for (var number = 6; number <= 20; number++)
        {
            queue.Write(Frame(number));
            last = Read(queue);
        }

        Assert.InRange(20 - last, 0, 2);
    }

    [Fact]
    public void ASmallLag_DoesNotStayForever()
    {
        // Three frames at once is ordinary jitter, but when they keep running behind after
        // that, the echo canceller hears the speakers 20 ms late for the rest of the call.
        var queue = new EchoReferenceQueue();
        for (var number = 1; number <= 3; number++)
        {
            queue.Write(Frame(number));
        }

        Read(queue);
        var last = 0f;
        for (var number = 4; number <= 250; number++)
        {
            queue.Write(Frame(number));
            last = Read(queue);
        }

        Assert.InRange(250 - last, 0, 1);
    }

    [Fact]
    public void ABusyMicrophone_KeepsTheReferenceThatBelongsToIt()
    {
        // The processing thread stalled for 100 ms: both sides wait equally long, so the
        // reference is not late and nothing may be thrown away.
        var queue = new EchoReferenceQueue();
        for (var number = 1; number <= 10; number++)
        {
            queue.Write(Frame(number));
        }

        for (var number = 1; number <= 10; number++)
        {
            Assert.Equal(number, Read(queue, microphoneBacklog: (10 - number) * FrameSize));
        }
    }

    [Fact]
    public void SmallJitter_IsAbsorbedWithoutSkipping()
    {
        var queue = new EchoReferenceQueue();
        queue.Write(Frame(1));
        Assert.Equal(1f, Read(queue));

        // Every other frame comes one turn late, the way a 20 ms device delivers them.
        var previous = 1f;
        Read(queue);
        for (var number = 2; number <= 41; number += 2)
        {
            queue.Write(Frame(number));
            queue.Write(Frame(number + 1));
            for (var turn = 0; turn < 2; turn++)
            {
                var value = Read(queue);
                Assert.Equal(previous + 1, value);
                previous = value;
            }
        }
    }

    [Fact]
    public void ItRemembersHowOftenAndHowFarTheReferenceRanBehind()
    {
        var queue = new EchoReferenceQueue();
        Assert.Equal(0, queue.Skips);

        for (var number = 1; number <= 8; number++)
        {
            queue.Write(Frame(number));
        }

        Read(queue);

        Assert.Equal(1, queue.Skips);
        Assert.Equal(70, queue.WorstLagMilliseconds);
    }

    [Fact]
    public void AReferenceThatKeepsUpHasNothingToReport()
    {
        var queue = new EchoReferenceQueue();
        for (var number = 1; number <= 250; number++)
        {
            queue.Write(Frame(number));
            Read(queue);
        }

        Assert.Equal(0, queue.Skips);
        Assert.Equal(0, queue.WorstLagMilliseconds);
    }
}
