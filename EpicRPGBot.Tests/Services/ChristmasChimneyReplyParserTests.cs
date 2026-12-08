using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;
using Xunit;

namespace EpicRPGBot.Tests.Services;

public sealed class ChristmasChimneyReplyParserTests
{
    [Theory]
    [InlineData("Christmas chimney cooldown: ✅")]
    [InlineData("**Christmas chimney cooldown**: :white_check_mark:")]
    [InlineData("**Christmas chimney cooldown:** :white_check_mark:")]
    [InlineData("Christmas chimney cooldown: \u200bwhite_check_mark")]
    public void ReadCooldownRecognizesReadyMarkerInRenderedDiscordText(string chimneyLine)
    {
        var snapshot = new DiscordMessageSnapshot("42", "exampleplayer — cooldowns\nChristmas chimney cooldown:",
            "EPIC RPG", "exampleplayer — cooldowns\n" + chimneyLine + "\n🎁 Rewards");

        Assert.Equal(TimeSpan.Zero, ChristmasChimneyReplyParser.ReadCooldown(snapshot));
    }

    [Fact]
    public void ReadCooldownFindsCheckMarkWhenDiscordJoinsTheEmbedHeadingAndBody()
    {
        var snapshot = new DiscordMessageSnapshot("42", "exampleplayer — cooldowns\nChristmas chimney cooldown:\nRewards",
            "EPIC RPG", "EPIC RPGexampleplayer — cooldownsChristmas chimney cooldown:✅🎁Rewards");

        Assert.Equal(TimeSpan.Zero, ChristmasChimneyReplyParser.ReadCooldown(snapshot));
        Assert.Equal("exampleplayer", ChristmasChimneyReplyParser.ReadCooldownOwner(snapshot));
    }

    [Theory]
    [InlineData("🕓 2h 59m 42s", 10782)]
    [InlineData(":clock4: 9s", 9)]
    [InlineData("0s", 1)]
    public void ReadCooldownParsesTheServerCountdown(string status, int expectedSeconds)
    {
        var snapshot = new DiscordMessageSnapshot("42",
            "exampleplayer — cooldowns\nChristmas chimney cooldown: " + status + "\n✅ ~~ vote", "EPIC RPG");

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), ChristmasChimneyReplyParser.ReadCooldown(snapshot));
    }

    [Theory]
    [InlineData("exampleplayer — cooldowns\n✅ ~~ vote", "EPIC RPG")]
    [InlineData("Christmas chimney cooldown:\n✅ ~~ vote", "EPIC RPG")]
    [InlineData("Christmas chimney cooldown: ✅", "Another player")]
    public void ReadCooldownRequiresASeasonalStatusFromEpicRpg(string text, string author)
    {
        Assert.Null(ChristmasChimneyReplyParser.ReadCooldown(new DiscordMessageSnapshot("42", text, author)));
    }

    [Fact]
    public void ReadCooldownOwnerUsesTheEmbedHeadingEvenOutsideTheSeason()
    {
        const string cooldownSheet = "EPIC RPG\nExamplePlayer — cooldowns\n🎁 Rewards\n✅ ~~ vote";
        Assert.Equal("ExamplePlayer", ChristmasChimneyReplyParser.ReadCooldownOwner(
            new DiscordMessageSnapshot("42", cooldownSheet, "EPIC RPG")));
    }

    [Fact]
    public void StuckReplyIsRecognizedAndDoesNotAdvanceTheRegularScheduler()
    {
        var snapshot = new DiscordMessageSnapshot("42",
            "exampleplayer went through a chimney and found nothing...\nAlso, exampleplayer is now stuck in the chimney...\n" +
            "Now you can't use any command until you get unstuck in 5 minutes!", "EPIC RPG");

        Assert.True(ChristmasChimneyReplyParser.IsStuckReply(snapshot));
        Assert.False(TrackedCommandResponseClassifier.LooksLikeTrackedCommandResponse(snapshot));
        Assert.False(ChristmasChimneyReplyParser.IsStuckReply(
            new DiscordMessageSnapshot("43", "exampleplayer went through a chimney and found nothing...", "EPIC RPG")));
        Assert.False(ChristmasChimneyReplyParser.IsStuckReply(
            new DiscordMessageSnapshot("44", snapshot.Text, "Another player")));
    }

    [Fact]
    public void AnUnconfirmedVisitCannotBeBlindlyResent()
    {
        Assert.False(DiscordCommandSendPolicy.AllowsBlindResend(" RPG   XMAS CHIMNEY "));
    }
}
