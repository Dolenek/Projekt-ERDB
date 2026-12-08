using System;
using EpicRPGBot.UI.Models;

namespace EpicRPGBot.UI
{
    public sealed partial class BotEngine
    {
        private bool TryBeginReactiveHandling(DiscordMessageSnapshot snapshot, string reaction = null)
        {
            var messageId = snapshot?.Id;
            return _messageReactionGate.TryBegin(reaction == null ? messageId : messageId + ":" + reaction);
        }

        private void SendEventReply(string reply, bool logOutgoing = false)
        {
            Action<DiscordMessageSnapshot> onOutgoing = logOutgoing
                ? outgoing => OnCommandSent?.Invoke(reply, outgoing)
                : null;
            _ = SendRawWithGlobalCooldownAsync(reply, onOutgoingRegistered: onOutgoing, eventReply: true);
        }
    }
}
