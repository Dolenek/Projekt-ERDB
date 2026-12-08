using System;
using System.Threading.Tasks;

namespace EpicRPGBot.UI
{
    public sealed partial class BotEngine
    {
        private async Task<bool> EnterSendLaneAsync(string text, bool allowDuringGuard,
            bool allowDuringInteractivePrompt = false, bool eventReply = false)
        {
            try
            {
                while (!ReportBlockedOutgoingForGuard(text, allowDuringGuard) &&
                    await WaitForInteractivePromptWindowAsync(allowDuringInteractivePrompt))
                {
                    await _sendGate.WaitAsync(_stopCancellation.Token, eventReply);
                    var keepLane = false;
                    try
                    {
                        if (ReportBlockedOutgoingForGuard(text, allowDuringGuard)) return false;
                        if (!allowDuringInteractivePrompt && IsInteractivePromptPending()) continue;

                        await RespectMinimumCommandGapAsync();
                        if (!eventReply && _running && !_awaitingStartupMessageCutoff)
                            await ProcessIncomingMessagesAsync();

                        _stopCancellation.Token.ThrowIfCancellationRequested();
                        if (ReportBlockedOutgoingForGuard(text, allowDuringGuard)) return false;
                        if ((!allowDuringInteractivePrompt && IsInteractivePromptPending()) ||
                            (!eventReply && _sendGate.HasWaitingPriority)) continue;

                        keepLane = true;
                        return true;
                    }
                    finally
                    {
                        if (!keepLane) _sendGate.Release();
                    }
                }
            }
            catch (OperationCanceledException) { }

            return false;
        }
    }
}
