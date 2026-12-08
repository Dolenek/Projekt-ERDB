using EpicRPGBot.UI.Services;
using Xunit;

namespace EpicRPGBot.Tests.Services;

public sealed class BotSendLaneTests
{
    [Fact]
    public async Task EventReplyTakesTheNextSlotAheadOfAnAlreadyQueuedCommand()
    {
        var lane = new BotSendLane();
        await lane.WaitAsync();
        var queuedCommand = lane.WaitAsync();
        var eventReply = lane.WaitAsync(priority: true);

        Assert.True(lane.HasWaitingPriority);
        lane.Release();
        await eventReply.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.False(queuedCommand.IsCompleted);

        lane.Release();
        await queuedCommand.WaitAsync(TimeSpan.FromSeconds(2));
        lane.Release();
    }

    [Fact]
    public async Task CancelledEventReplyLeavesTheLaneAvailableToTheNextCommand()
    {
        var lane = new BotSendLane();
        using var cancellation = new CancellationTokenSource();
        await lane.WaitAsync();
        var eventReply = lane.WaitAsync(cancellation.Token, priority: true);
        var waitingCommand = lane.WaitAsync();

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => eventReply);
        Assert.False(lane.HasWaitingPriority);

        lane.Release();
        await waitingCommand.WaitAsync(TimeSpan.FromSeconds(2));
        lane.Release();
    }
}
