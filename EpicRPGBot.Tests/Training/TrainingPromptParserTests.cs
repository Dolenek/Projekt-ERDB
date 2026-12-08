using System.Collections.Generic;
using EpicRPGBot.UI.Models;
using EpicRPGBot.UI.Training;
using Xunit;

namespace EpicRPGBot.Tests.Training
{
    public sealed class TrainingPromptParserTests
    {
        private const string TestPlayerName = "testplayer";

        [Fact]
        public void Parse_CountQuestionForestLogs_ResolvesCorrectAnswer()
        {
            var parser = new TrainingPromptParser();
            var snapshot = new DiscordMessageSnapshot(
                "training-1",
                TestPlayerName + " is training in the forest!",
                renderedText: TestPlayerName + " is training in the forest!\n:MEGAlog::SUPERlog::SUPERlog::EPIClog::MEGAlog:\nHow many :SUPERlog: do you see? you have 15 seconds!",
                buttons: new List<DiscordMessageButton>
                {
                    new DiscordMessageButton("0", 0, 0),
                    new DiscordMessageButton("1", 0, 1),
                    new DiscordMessageButton("2", 0, 2),
                    new DiscordMessageButton("3", 1, 0),
                    new DiscordMessageButton("4", 1, 1),
                    new DiscordMessageButton("5", 1, 2)
                });

            var resolution = parser.Parse(snapshot);

            Assert.True(resolution.IsTrainingPrompt);
            Assert.True(resolution.IsResolved);
            Assert.Equal(TrainingPromptKind.CountQuestion, resolution.Kind);
            Assert.Equal("2", resolution.AnswerText);
            Assert.Equal("2", resolution.PreferredButtonLabel);
        }

        [Fact]
        public void Parse_YesNoQuestionWithInlineEmoji_ResolvesNo()
        {
            var parser = new TrainingPromptParser();
            var snapshot = new DiscordMessageSnapshot(
                "training-2",
                TestPlayerName + " is training in the... casino?",
                renderedText: TestPlayerName + " is training in the... casino?\nIs this a DICE ? :gem:\nAnswer with yes or no! You have 15 seconds!",
                buttons: new List<DiscordMessageButton>
                {
                    new DiscordMessageButton("yes", 0, 0),
                    new DiscordMessageButton("no", 0, 1)
                });

            var resolution = parser.Parse(snapshot);

            Assert.True(resolution.IsTrainingPrompt);
            Assert.True(resolution.IsResolved);
            Assert.Equal(TrainingPromptKind.YesNoMatch, resolution.Kind);
            Assert.Equal("no", resolution.AnswerText);
            Assert.Equal("no", resolution.PreferredButtonLabel);
        }

        [Fact]
        public void Parse_YesNoQuestionWithEmojiOnNextLine_ResolvesNo()
        {
            var parser = new TrainingPromptParser();
            var snapshot = new DiscordMessageSnapshot(
                "training-3",
                TestPlayerName + " is training in the... casino?",
                renderedText: TestPlayerName + " is training in the... casino?\nIs this a DICE ?\n:gem:\nAnswer with yes or no! You have 15 seconds!",
                buttons: new List<DiscordMessageButton>
                {
                    new DiscordMessageButton("yes", 0, 0),
                    new DiscordMessageButton("no", 0, 1)
                });

            var resolution = parser.Parse(snapshot);

            Assert.True(resolution.IsTrainingPrompt);
            Assert.True(resolution.IsResolved);
            Assert.Equal(TrainingPromptKind.YesNoMatch, resolution.Kind);
            Assert.Equal("no", resolution.AnswerText);
            Assert.Equal("no", resolution.PreferredButtonLabel);
        }

        [Fact]
        public void Parse_YesNoQuestionDiamondVersusGem_ResolvesYes()
        {
            var parser = new TrainingPromptParser();
            var snapshot = new DiscordMessageSnapshot(
                "training-4",
                TestPlayerName + " is training in the... casino?",
                renderedText: TestPlayerName + " is training in the... casino?\nIs this a DIAMOND ? :gem:\nAnswer with yes or no! You have 15 seconds!",
                buttons: new List<DiscordMessageButton>
                {
                    new DiscordMessageButton("yes", 0, 0),
                    new DiscordMessageButton("no", 0, 1)
                });

            var resolution = parser.Parse(snapshot);

            Assert.True(resolution.IsTrainingPrompt);
            Assert.True(resolution.IsResolved);
            Assert.Equal(TrainingPromptKind.YesNoMatch, resolution.Kind);
            Assert.Equal("yes", resolution.AnswerText);
            Assert.Equal("yes", resolution.PreferredButtonLabel);
        }

        [Theory]
        [InlineData("DICE", " :game_die:", "yes")]
        [InlineData("DICE", "\n:game_die:", "yes")]
        [InlineData("DICE", " 🎲", "yes")]
        [InlineData("DIAMOND", " :game_die:", "no")]
        public void Parse_CasinoQuestionRecognizesDiscordDice(string item, string emoji, string answer)
        {
            var entrance = TestPlayerName + " is training in the... casino?";
            var snapshot = new DiscordMessageSnapshot("training-casino", entrance,
                renderedText: $"{entrance}\nIs this a {item} ?{emoji}\nAnswer with yes or no! You have 15 seconds!");

            var resolution = new TrainingPromptParser().Parse(snapshot);

            Assert.True(resolution.IsResolved);
            Assert.Equal(TrainingPromptKind.YesNoMatch, resolution.Kind);
            Assert.Equal(answer, resolution.AnswerText);
            Assert.Equal(answer, resolution.PreferredButtonLabel);
        }

        [Fact]
        public void Parse_FishPromptAttachedToGuardClear_ResolvesChoice()
        {
            var parser = new TrainingPromptParser();
            var snapshot = new DiscordMessageSnapshot(
                "training-after-guard",
                "EPIC GUARD: Everything seems fine testplayer, keep playing\n" +
                TestPlayerName + " is training in the river!",
                renderedText:
                    "EPIC GUARD: Everything seems fine testplayer, keep playing\n" +
                    TestPlayerName + " is training in the river!\n" +
                    "What is the name of this fish? :EPICfish:\n" +
                    "1 - normie fish\n2 - golden fish\n3 - EPIC fish\n" +
                    "Answer with a 1, 2 or 3! You have 15 seconds!",
                buttons: new List<DiscordMessageButton>
                {
                    new DiscordMessageButton("normie fish", 0, 0),
                    new DiscordMessageButton("golden fish", 0, 1),
                    new DiscordMessageButton("EPIC fish", 0, 2)
                });

            var resolution = parser.Parse(snapshot);

            Assert.True(resolution.IsTrainingPrompt);
            Assert.True(resolution.IsResolved);
            Assert.Equal(TrainingPromptKind.FishChoice, resolution.Kind);
            Assert.Equal("3", resolution.AnswerText);
            Assert.Equal("EPIC fish", resolution.PreferredButtonLabel);
        }
    }
}
