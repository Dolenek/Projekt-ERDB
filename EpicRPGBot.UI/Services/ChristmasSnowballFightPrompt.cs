using System.Text.RegularExpressions;
using EpicRPGBot.UI.Models;

namespace EpicRPGBot.UI.Services
{
    internal static class ChristmasSnowballFightPrompt
    {
        private static readonly Regex Prompt = new Regex(
            @"EPIC\s+NPC\s+started\s+a\s+snowball\s+fight\s+with\s+you\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex FightOption = new Regex(
            @"fight\s*[-–—]\s*throw\s+snowballs\s+to\s+the\s+EPIC\s+NPC\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Formatting = new Regex(@"\*\*|`|\p{Cf}");

        public static bool IsMatch(DiscordMessageSnapshot snapshot) =>
            DiscordMessageIdentity.IsEpic(snapshot) &&
            (MatchesText(snapshot.Text) || MatchesText(snapshot.RenderedText));

        private static bool MatchesText(string text)
        {
            var normalized = Formatting.Replace(text, string.Empty);
            return Prompt.IsMatch(normalized) || FightOption.IsMatch(normalized);
        }
    }
}
