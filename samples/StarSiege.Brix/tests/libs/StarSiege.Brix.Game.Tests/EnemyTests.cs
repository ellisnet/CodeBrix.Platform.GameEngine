using System;
using System.Numerics;
using SilverAssertions;
using Xunit;

namespace StarSiege.Brix.Game.Tests;

/// <summary>
/// Tests for <see cref="Enemy"/>.
/// </summary>
public class EnemyTests
{
    private const float Step = 1f / 120;

    [Theory]
    [InlineData(1, 0, 1, 1, 100)]
    [InlineData(2, 0, 2, 2, 200)]
    [InlineData(3, 1, 3, 5, 300)]
    public void Each_kind_has_its_own_health_and_score(int wave, int index, int kind, int health, int score)
    {
        //Arrange + Act
        var enemy = new Enemy(wave, index, secondsToFirstShot: 1);

        //Assert
        enemy.Kind.Should().Be(kind);
        enemy.Health.Should().Be(health);
        enemy.Score.Should().Be(score);
    }

    [Fact]
    public void An_enemy_flies_through_the_playfield_and_leaves_it_below()
    {
        //Arrange
        for (int wave = 1; wave <= WaveSchedule.WaveCount; wave++)
        {
            for (int index = 0; index < WaveSchedule.EnemyCount(wave); index++)
            {
                var enemy = new Enemy(wave, index, secondsToFirstShot: 1);
                float time = 0;

                //Act
                while (!enemy.HasLeft && time < 30)
                {
                    enemy.Advance(Step);
                    time += Step;
                    enemy.Position.X.Should().BeInRange(30, Playfield.Width - 30);
                }

                //Assert
                enemy.HasLeft.Should().BeTrue();
            }
        }
    }

    [Fact]
    public void TryFire_waits_until_the_enemy_is_ready_and_well_inside_the_playfield()
    {
        //Arrange
        var enemy = new Enemy(wave: 1, index: 0, secondsToFirstShot: 0.1f);

        //Act
        enemy.Advance(1f); //Ready, but only 82 below the upper edge.
        bool tooHigh = enemy.TryFire();
        enemy.Advance(1f);
        bool inside = enemy.TryFire();
        bool again = enemy.TryFire();
        enemy.Advance(2.3f);
        bool later = enemy.TryFire();
        enemy.Advance(2.3f);
        bool tooLow = enemy.TryFire();

        //Assert
        tooHigh.Should().BeFalse();
        inside.Should().BeTrue();
        again.Should().BeFalse();
        later.Should().BeTrue();
        tooLow.Should().BeFalse();
    }
}
