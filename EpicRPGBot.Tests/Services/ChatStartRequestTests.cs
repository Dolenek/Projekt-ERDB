using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Services;
using Xunit;

namespace EpicRPGBot.Tests.Services;

public sealed class ChatStartRequestTests
{
    [Theory]
    [InlineData("ExamplePlayer\n20:07\n start  ", "ExamplePlayer", true)]
    [InlineData("START", "ExamplePlayer", true)]
    [InlineData("The EPIC NPC started a snowball fight with you!", "", false)]
    [InlineData("ExamplePlayer\nSTART\nMore text", "ExamplePlayer", false)]
    [InlineData("START", "EPIC RPG", false)]
    public void StartRequiresAStandalonePlayerCommand(string text, string author, bool expected)
    {
        Assert.Equal(expected, ChatStartRequest.IsMatch(new DiscordMessageSnapshot("42", text, author)));
    }
}
