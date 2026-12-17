using System;
using WifiFix.Core;
using Xunit;

public class RunCancelTests
{
    [Fact]
    public void Check_does_nothing_until_stop_is_pressed()
    {
        RunCancel.Reset();
        RunCancel.Check();
        Assert.False(RunCancel.Requested);
    }

    [Fact]
    public void Request_makes_the_next_check_throw_and_reset_clears_it()
    {
        try
        {
            RunCancel.Request();
            Assert.True(RunCancel.Requested);
            Assert.Throws<OperationCanceledException>(() => RunCancel.Check());
        }
        finally { RunCancel.Reset(); }
        RunCancel.Check();   // no throw after reset
    }
}
