using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SilverAssertions;
using Xunit;

namespace StarSiege.Brix.Game.Tests;

/// <summary>
/// Tests for <see cref="WaveSchedule"/>.
/// </summary>
public class WaveScheduleTests
{
    private const float Step = 1f / 120;

    private readonly WaveSchedule _waves = new();

    [Fact]
    public void The_first_wave_is_announced_before_it_comes()
    {
        //Arrange
        _waves.Restart();

        //Act
        var early = Advance(1.4f, enemiesLeft: 0);
        bool wasIncoming = _waves.IsIncoming;
        var later = Advance(0.2f, enemiesLeft: 0);

        //Assert
        early.Should().BeEmpty();
        wasIncoming.Should().BeTrue();
        later.Should().Equal(WaveEvent.SpawnEnemy);
        _waves.IsIncoming.Should().BeFalse();
        _waves.Wave.Should().Be(1);
    }

    [Fact]
    public void A_wave_sends_its_enemies_one_after_the_other()
    {
        //Arrange
        _waves.Restart();
        Advance(1.5f + Step, enemiesLeft: 0);
        int first = _waves.SpawnedCount;

        //Act
        Advance(0.5f, enemiesLeft: 1);
        int beforeInterval = _waves.SpawnedCount;
        Advance(0.1f, enemiesLeft: 1);
        int afterInterval = _waves.SpawnedCount;
        Advance(60f, enemiesLeft: 1);

        //Assert
        first.Should().Be(1);
        beforeInterval.Should().Be(1);
        afterInterval.Should().Be(2);
        _waves.SpawnedCount.Should().Be(WaveSchedule.EnemyCount(1));
        _waves.Wave.Should().Be(1); //One of its ships is still there.
    }

    [Fact]
    public void The_next_wave_begins_when_no_enemy_is_left()
    {
        //Arrange
        _waves.Restart();
        Advance(30f, enemiesLeft: 1);

        //Act
        Advance(Step, enemiesLeft: 0);

        //Assert
        _waves.Wave.Should().Be(2);
        _waves.IsIncoming.Should().BeTrue();
        _waves.SpawnedCount.Should().Be(0);
    }

    [Fact]
    public void The_Dreadnought_comes_once_after_the_last_wave()
    {
        //Arrange
        _waves.Restart();

        //Act - every ship is destroyed as soon as it appears
        var events = Advance(120f, enemiesLeft: 0);

        //Assert
        events.Count(e => e == WaveEvent.SpawnEnemy).Should().Be(10 + 12 + 14 + 16 + 18);
        events.Count(e => e == WaveEvent.SpawnBoss).Should().Be(1);
        events[^1].Should().Be(WaveEvent.SpawnBoss);
        _waves.IsOver.Should().BeTrue();
        _waves.IsIncoming.Should().BeFalse();
    }

    [Fact]
    public void Restart_goes_back_to_the_first_wave()
    {
        //Arrange
        _waves.Restart();
        Advance(120f, enemiesLeft: 0);

        //Act
        _waves.Restart();

        //Assert
        _waves.Wave.Should().Be(1);
        _waves.IsIncoming.Should().BeTrue();
        _waves.SpawnedCount.Should().Be(0);
    }

    [Theory]
    [InlineData(1, new[] { 1, 1, 1, 1, 1, 1 })]
    [InlineData(2, new[] { 2, 2, 2, 2, 2, 2 })]
    [InlineData(3, new[] { 1, 3, 1, 3, 1, 3 })]
    [InlineData(4, new[] { 3, 2, 2, 3, 2, 2 })]
    [InlineData(5, new[] { 1, 2, 3, 1, 2, 3 })]
    public void EnemyKind_mixes_the_kinds_of_each_wave(int wave, int[] expected)
    {
        //Arrange + Act
        var kinds = Enumerable.Range(0, 6).Select(index => WaveSchedule.EnemyKind(wave, index));

        //Assert
        kinds.Should().Equal(expected);
    }

    [Theory]
    [InlineData(1, 0, 90)]
    [InlineData(1, 6, 630)]
    [InlineData(1, 7, 90)]
    [InlineData(2, 0, 125)]
    [InlineData(4, 1, 595)]
    public void EnemyOrigin_lies_above_the_playfield(int wave, int index, float x)
    {
        //Arrange + Act
        var origin = WaveSchedule.EnemyOrigin(wave, index);

        //Assert
        origin.Should().Be(new Vector2(x, -45));
    }

    private List<WaveEvent> Advance(float seconds, int enemiesLeft)
    {
        var events = new List<WaveEvent>();

        for (float time = 0; time < seconds; time += Step)
        {
            var next = _waves.Advance(Step, enemiesLeft, out _);

            if (next != WaveEvent.None)
                events.Add(next);
        }

        return events;
    }
}
