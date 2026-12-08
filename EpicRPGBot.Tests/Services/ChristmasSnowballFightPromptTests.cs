using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;
using Xunit;

namespace EpicRPGBot.Tests.Services;

public sealed class ChristmasSnowballFightPromptTests
{
    [Theory]
    [InlineData("SUDDENLY, the EPIC NPC started a snowball fight with you!")]
    [InlineData("**SUDDENLY**, the **EPIC NPC** started a snowball fight with\nyou!")]
    [InlineData("exampleplayerSUDDENLY,the **EPIC NPC** star\u200bted a snowball fight with\r\nyou!")]
    [InlineData("The EPIC NPC started a snowball fight with you")]
    public void RecognizesSnowballPromptInsideEpicRpgHuntReply(string prompt)
    {
        const string huntReply = "exampleplayer found and killed a BABY DEMON";
        var snapshot = new DiscordMessageSnapshot("42", huntReply, "EPIC RPG",
            huntReply + "\n" + prompt + "\nWhat will you do, exampleplayer?");

        Assert.True(ChristmasSnowballFightPrompt.IsMatch(snapshot));
        Assert.False(ChatStartRequest.IsMatch(snapshot));
    }

    [Theory]
    [InlineData("`fight` - throw snowballs to the EPIC NPC")]
    [InlineData("fight – throw snowballs to the **EPIC NPC**")]
    public void RecognizesTheFightOptionWhenTheHeadingIsUnavailable(string option)
    {
        var snapshot = new DiscordMessageSnapshot("42", "What will you do, exampleplayer?\n" + option, "EPIC RPG");

        Assert.True(ChristmasSnowballFightPrompt.IsMatch(snapshot));
    }

    [Theory]
    [InlineData("SUDDENLY, the EPIC NPC started a snowball fight with you!", "Another player")]
    [InlineData("Your snowball fight with the EPIC NPC has ended!", "EPIC RPG")]
    [InlineData("You throw snowballs to the EPIC NPC...\nThe EPIC NPC won!\nexampleplayer got 29 snowballs and 15 presents", "EPIC RPG")]
    public void IgnoresCopiedPromptsAndSnowballResults(string text, string author)
    {
        Assert.False(ChristmasSnowballFightPrompt.IsMatch(new DiscordMessageSnapshot("42", text, author)));
    }
}
