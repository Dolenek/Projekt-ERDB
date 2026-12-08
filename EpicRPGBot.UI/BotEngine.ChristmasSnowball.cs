using System;
using System.Collections.Generic;
using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;

namespace EpicRPGBot.UI
{
    public sealed partial class BotEngine
    {
        private string _snowballScanAfterId;

        private bool TryHandleSnowballFight(DiscordMessageSnapshot snapshot)
        {
            if (!ChristmasSnowballFightPrompt.IsMatch(snapshot)) return false;

            if (_running && TryBeginReactiveHandling(snapshot, "snowball"))
                SendEventReply("fight", logOutgoing: true);

            return true;
        }

        private void ObserveRecentSnowballPrompts(IReadOnlyList<DiscordMessageSnapshot> snapshots)
        {
            if (!_running || string.IsNullOrEmpty(_snowballScanAfterId) || IsGuardIncidentActive ||
                _interactivePromptGate.IsCardHandPending ||
                _commandPause.GetRemaining(DateTimeOffset.UtcNow) > TimeSpan.Zero) return;

            foreach (var snapshot in snapshots)
            {
                if (DiscordMessageChronology.IsAfter(snapshot?.Id, _snowballScanAfterId))
                    TryHandleSnowballFight(snapshot);
            }
        }
    }
}
