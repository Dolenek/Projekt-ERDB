using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;
using Xunit;

namespace EpicRPGBot.Tests.Services;

public sealed class ChristmasPresentientPromptTests
{
    [Theory]
    [InlineData("YOU HAVE ENCOUNTERED THE PRESENTIENT")]
    [InlineData("YOU HAVE ENCOUNTEREDTHE PRESENTIENT")]
    [InlineData("YOU HAVE ENCOUNTERED 🎁 THE PRESENTIENT")]
    [InlineData("YOU HAVE ENCOUNTERED:thepresentient:THE PRESENTIENT")]
    [InlineData("YOU HAVE ENCOUNTERED <:thepresentient:123> **THE PRESENTIENT**")]
    [InlineData("YOU HAVE ENCOUNTERED [:thepresentient:](https://example.invalid/emoji.webp?size=56) **THE PRESENTIENT**")]
    public void RecognizesPresentientInsideASeparateEpicRpgEmbed(string heading)
    {
        var snapshot = new DiscordMessageSnapshot("42", "00:49", "EPIC RPG",
            heading + "\nWhat will you do, exampleplayer?\nthrow – throw holly leaves to the world boss\nrun – run away");

        Assert.True(ChristmasPresentientPrompt.IsMatch(snapshot));
    }

    [Theory]
    [InlineData("YOU HAVE ENCOUNTERED THE PRESENTIENT", "ExamplePlayer")]
    [InlineData("YOU HAVE ENCOUNTERED CHRISTMAS REINDEER", "EPIC RPG")]
    [InlineData("You threw holly leaves at THE PRESENTIENT!", "EPIC RPG")]
    public void IgnoresCopiedPromptsOtherEncountersAndResults(string text, string author)
    {
        var snapshot = new DiscordMessageSnapshot("42", text, author);

        Assert.False(ChristmasPresentientPrompt.IsMatch(snapshot));
    }
}
