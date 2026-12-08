using System;
using EpicRPGBot.UI.Models;

namespace EpicRPGBot.UI.Services
{
    internal static class ChatStartRequest
    {
        public static bool IsMatch(DiscordMessageSnapshot snapshot)
        {
            if (snapshot == null || DiscordMessageIdentity.IsEpic(snapshot)) return false;

            var message = snapshot.Text.TrimEnd();
            var lastLine = message.Substring(message.LastIndexOf('\n') + 1).Trim();
            return string.Equals(lastLine, "START", StringComparison.OrdinalIgnoreCase);
        }
    }
}
