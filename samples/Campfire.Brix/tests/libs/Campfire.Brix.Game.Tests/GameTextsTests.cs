using System;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using SilverAssertions;
using Xunit;

namespace Campfire.Brix.Game.Tests;

/// <summary>Tests for the words on the screen.</summary>
public class GameTextsTests
{
    [Fact]
    public void Every_hint_but_none_has_plain_words_for_every_device()
    {
        foreach (GameHint hint in Enum.GetValues<GameHint>())
        {
            foreach ((string wood, string call) in new[] { ("E", "Space bar"), ("A", "X"), ("Cross", "Square") })
            {
                //Act
                string text = GameTexts.Hint(hint, wood, call);

                //Assert
                (text.Length > 0).Should().Be(hint != GameHint.None);
                text.All(character => character is >= ' ' and <= '~').Should().BeTrue();
            }
        }
    }

    [Theory]
    [InlineData(0f, 10f, "ahead of you")]
    [InlineData(0f, -20f, "behind you")]
    [InlineData(-20f, -4.2f, "to your right")]
    [InlineData(20f, -4.2f, "to your left")]
    public void A_direction_is_told_as_the_camera_sees_it(float x, float z, string expected)
    {
        //Arrange
        GameSnapshot state = new CampfireGame(GameBalance.Default, 1).Current;

        //Act
        string text = GameTexts.Direction(state, new Vector2(x, z));

        //Assert
        text.Should().Be(expected);
    }

    [Theory]
    [InlineData(41f, "41 seconds")]
    [InlineData(61f, "1 minute and 1 second")]
    [InlineData(245.9f, "4 minutes and 5 seconds")]
    public void A_duration_is_told_in_words(float seconds, string expected)
    {
        //Act + Assert
        GameTexts.Duration(seconds).Should().Be(expected);
    }

    [Fact]
    public void The_missing_friends_are_listed()
    {
        //Arrange
        GameSnapshot state = new CampfireGame(GameBalance.Default, 1).Current;

        //Act + Assert
        GameTexts.StillMissing(state).Should().Be("the cat, the dog, the pig, the bunny and the panda");
    }

    [Fact]
    public void The_fire_is_told_in_words()
    {
        //Arrange
        GameBalance balance = GameBalance.Default;

        //Act + Assert
        GameTexts.Fire(1f, balance).Should().Be("burning well");
        GameTexts.Fire(0.5f, balance).Should().Be("burning");
        GameTexts.Fire(balance.LowFire - 0.01f, balance).Should().Be("low!");
        GameTexts.Fire(0.1f, balance).Should().Be("almost out!");
        GameTexts.Fire(0f, balance).Should().Be("out");
    }

    [Fact]
    public void Headings_turn_the_short_way()
    {
        //Act + Assert
        Headings.Turn(3f, -3f).Should().BeApproximately(MathF.Tau - 6f, 0.001f);
        Headings.Of(Headings.Direction(1.2f)).Should().BeApproximately(1.2f, 0.001f);
        Vector2.Dot(Headings.Right(0.7f), Headings.Direction(0.7f)).Should().BeApproximately(0f, 0.001f);
    }
}
