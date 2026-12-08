#nullable enable
using System;
using System.Text.RegularExpressions;
using EpicRPGBot.UI.Models;

namespace EpicRPGBot.UI.Services
{
    internal static class ChristmasChimneyReplyParser
    {
        public const string Command = "rpg xmas chimney";
        public static readonly TimeSpan Cooldown = TimeSpan.FromHours(3);
        public static readonly TimeSpan StuckDuration = TimeSpan.FromMinutes(5);

        private const RegexOptions MatchOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex CooldownLine = new Regex(
            @"Christmas[\p{Zs}\t]+chimney[\p{Zs}\t]+cooldown(?:\*\*)?:(?:\*\*)?(?<status>[^\r\n]*)",
            MatchOptions);
        private static readonly Regex CooldownHeading = new Regex(
            @"^[\p{Zs}\t]*(?<owner>[^\r\n]+?)[\p{Zs}\t]+[—–-][\p{Zs}\t]+cooldowns\b",
            MatchOptions | RegexOptions.Multiline);
        private static readonly Regex Ready = new Regex(@"^[\p{Zs}\t\p{Cf}*]*(?:✅|:?white_check_mark\b:?)", MatchOptions);
        private static readonly Regex Countdown = new Regex(
            @"(?<!\d)(?:(?<hours>[0-9]{1,2})h\s*)?(?:(?<minutes>[0-9]{1,2})m\s*)?(?:(?<seconds>[0-9]{1,2})s)?[ \t*]*$",
            MatchOptions);
        private static readonly Regex Stuck = new Regex(@"\bstuck\s+in\s+the\s+chimney\b", MatchOptions);
        private static readonly Regex Visit = new Regex(@"\bwent\s+through\s+a\s+chimney\b", MatchOptions);

        public static TimeSpan? ReadCooldown(DiscordMessageSnapshot? snapshot)
        {
            if (snapshot == null || !DiscordMessageIdentity.IsEpic(snapshot)) return null;
            return ReadCooldownLine(snapshot.RenderedText) ?? ReadCooldownLine(snapshot.Text);
        }

        public static bool HasCooldownLine(DiscordMessageSnapshot snapshot) => Contains(CooldownLine, snapshot);

        public static bool IsStuckReply(DiscordMessageSnapshot? snapshot) =>
            snapshot != null && DiscordMessageIdentity.IsEpic(snapshot) && Contains(Stuck, snapshot);

        public static string? ReadCooldownOwner(DiscordMessageSnapshot? snapshot)
        {
            if (snapshot == null || !DiscordMessageIdentity.IsEpic(snapshot)) return null;

            var heading = CooldownHeading.Match(snapshot.Text);
            if (!heading.Success) heading = CooldownHeading.Match(snapshot.RenderedText);
            return heading.Success ? heading.Groups["owner"].Value.Trim() : null;
        }

        public static bool IsVisitReply(DiscordMessageSnapshot? snapshot) =>
            snapshot != null && DiscordMessageIdentity.IsEpic(snapshot) &&
            (Contains(Visit, snapshot) || Contains(Stuck, snapshot));

        private static TimeSpan? ReadCooldownLine(string text)
        {
            var line = CooldownLine.Match(text);
            if (!line.Success) return null;

            var status = line.Groups["status"].Value;
            if (Ready.IsMatch(status)) return TimeSpan.Zero;

            var countdown = Countdown.Match(status);
            var hours = countdown.Groups["hours"];
            var minutes = countdown.Groups["minutes"];
            var seconds = countdown.Groups["seconds"];
            if (!hours.Success && !minutes.Success && !seconds.Success) return null;

            var remaining = new TimeSpan(ReadUnit(hours), ReadUnit(minutes), ReadUnit(seconds));
            return remaining <= Cooldown
                ? (remaining > TimeSpan.Zero ? remaining : TimeSpan.FromSeconds(1))
                : (TimeSpan?)null;
        }

        private static int ReadUnit(Group unit) => int.TryParse(unit.Value, out var value) ? value : 0;

        private static bool Contains(Regex pattern, DiscordMessageSnapshot snapshot) =>
            pattern.IsMatch(snapshot.RenderedText) || pattern.IsMatch(snapshot.Text);
    }
}
