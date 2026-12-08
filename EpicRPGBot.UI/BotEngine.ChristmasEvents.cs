using System;
using System.Collections.Generic;
using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;

namespace EpicRPGBot.UI
{
    public sealed partial class BotEngine
    {
        private string _christmasEventScanAfterId;

        private bool TryHandleChristmasEvent(DiscordMessageSnapshot snapshot)
        {
            string reply;
            if (ChristmasSnowballFightPrompt.IsMatch(snapshot))
                reply = "fight";
            else if (ChristmasPresentientPrompt.IsMatch(snapshot))
                reply = "throw";
            else
                return false;

            if (_running && TryBeginReactiveHandling(snapshot, reply))
                SendEventReply(reply, logOutgoing: true);

            return true;
        }

        private void ObserveRecentChristmasEvents(IReadOnlyList<DiscordMessageSnapshot> snapshots)
        {
            if (!_running || string.IsNullOrEmpty(_christmasEventScanAfterId) || IsGuardIncidentActive ||
                _interactivePromptGate.IsCardHandPending ||
                _commandPause.GetRemaining(DateTimeOffset.UtcNow) > TimeSpan.Zero) return;

            foreach (var snapshot in snapshots)
            {
                if (DiscordMessageChronology.IsAfter(snapshot?.Id, _christmasEventScanAfterId))
                    TryHandleChristmasEvent(snapshot);
            }
        }
    }
}
