using System.Text.RegularExpressions;
using EpicRPGBot.UI.Models;

namespace EpicRPGBot.UI.Services
{
    internal static class ChristmasPresentientPrompt
    {
        private static readonly Regex Prompt = new Regex(
            @"\bYOU\s+HAVE\s+ENCOUNTERED[^\p{L}\p{N}]*" +
            @"(?:(?:\[:thepresentient:\]\([^\r\n)]*\)|<a?:thepresentient:\d+>|:thepresentient:)[^\p{L}\p{N}]*)?" +
            @"THE\s+PRESENTIENT\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsMatch(DiscordMessageSnapshot snapshot) =>
            DiscordMessageIdentity.IsEpic(snapshot) &&
            (Prompt.IsMatch(snapshot.Text) || Prompt.IsMatch(snapshot.RenderedText));
    }
}
