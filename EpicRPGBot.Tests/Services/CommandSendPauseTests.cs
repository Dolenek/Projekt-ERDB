using EpicRPGBot.UI.Services;
using Xunit;

namespace EpicRPGBot.Tests.Services;

public sealed class CommandSendPauseTests
{
    [Fact]
    public void ChimneyPauseExpiresFiveMinutesAfterTheReplyForThatAccount()
    {
        var replyUtc = new DateTimeOffset(2026, 12, 7, 14, 0, 0, TimeSpan.Zero);
        var pause = new CommandSendPause();
        pause.ExtendUntil(replyUtc + ChristmasChimneyReplyParser.StuckDuration);
        pause.ExtendUntil(replyUtc.AddMinutes(2));

        Assert.Equal(TimeSpan.FromSeconds(1), pause.GetRemaining(replyUtc.AddSeconds(299)));
        Assert.Equal(TimeSpan.Zero, pause.GetRemaining(replyUtc.AddMinutes(5)));
        Assert.Equal(TimeSpan.Zero, new CommandSendPause().GetRemaining(replyUtc));
    }

    [Fact]
    public async Task AQueuedSendCanBeCancelledDuringThePause()
    {
        var pause = new CommandSendPause();
        pause.ExtendUntil(DateTimeOffset.UtcNow.AddMinutes(5));
        using var cancellation = new CancellationTokenSource();

        var wait = pause.WaitAsync(cancellation.Token);
        Assert.False(wait.IsCompleted);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
    }
}
