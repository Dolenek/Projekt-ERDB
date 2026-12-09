using System;
using System.Text.RegularExpressions;

namespace EpicRPGBot.UI.Pets
{
    public sealed class PetFusionResult
    {
        public PetFusionResult(string id, string species, int tier)
        {
            Id = id;
            Species = species;
            Tier = tier;
        }

        public string Id { get; }
        public string Species { get; }
        public int Tier { get; }
    }

    public static class PetFusionReplyParser
    {
        private static readonly Regex ResultPattern = new Regex(
            @"^[ \t]*(?<owner>[^\n]+?)[ \t]+[—–-][ \t]*pets[ \t]*\n" +
            @"[ \t]*You have got a new pet![ \t]*\n\s*" +
            @"ID:[ \t]*(?<id>[A-Za-z0-9]+)[ \t]*\n" +
            @"[^\n]*?(?<species>[a-z][a-z -]*?)[ \t]+[—–-]\s*TIER\s+(?<tier>[IVX]+)\b",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

        public static PetFusionResult Parse(string text, string owner)
        {
            text = (text ?? "").Replace("\r", "").Replace("`", "").Replace("**", "");
            text = Regex.Replace(text, @":[a-zA-Z0-9_]+:", "");
            var result = ResultPattern.Match(text);
            if (!result.Success || !string.Equals(result.Groups["owner"].Value.Trim(), owner, StringComparison.Ordinal))
                return null;

            var tier = PetPageParser.RomanTier(result.Groups["tier"].Value);
            if (tier == 0) return null;
            return new PetFusionResult(result.Groups["id"].Value.ToUpperInvariant(),
                result.Groups["species"].Value.Trim(), tier);
        }
    }
}
