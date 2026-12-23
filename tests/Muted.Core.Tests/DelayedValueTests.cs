using Muted.Core.Dsp;

namespace Muted.Core.Tests;

public sealed class DelayedValueTests
{
    [Fact]
    public void GivesBackWhatWasPushedThatManyFramesAgo()
    {
        var value = new DelayedValue(longestDelay: 3);
        for (var frame = 1; frame <= 10; frame++)
        {
            value.Push(frame);
            Assert.Equal(frame, value.Ago(0));
            Assert.Equal(Math.Max(0, frame - 2), value.Ago(2));
            Assert.Equal(Math.Max(0, frame - 3), value.Ago(3));
        }
    }

    [Fact]
    public void RefusesToLookBackFurtherThanItRemembers() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new DelayedValue(2).Ago(3));

    [Fact]
    public void ResetForgets()
    {
        var value = new DelayedValue(1);
        value.Push(5f);
        value.Reset();
        Assert.Equal(0f, value.Ago(0));
    }
}
