using System.Linq;
using System.Numerics;
using SilverAssertions;
using Xunit;

namespace StarSiege.Brix.Game.Tests;

/// <summary>
/// Tests for <see cref="Dreadnought"/>.
/// </summary>
public class DreadnoughtTests
{
    private const float ShotRadius = 5;
    private const float Step = 1f / 120;

    private readonly Dreadnought _boss = new();

    [Fact]
    public void The_ship_has_a_reactor_two_turrets_and_two_outer_modules()
    {
        //Arrange + Act + Assert
        _boss.Parts.Select(part => part.Health).Should().Equal(56, 24, 24, 18, 18);
        _boss.Parts.Select(part => part.Core).Should().Equal(true, false, false, false, false);
        _boss.Health.Should().Be(140);
        _boss.IsCoreExposed.Should().BeFalse();
    }

    [Fact]
    public void The_shield_protects_the_reactor_while_another_part_is_left()
    {
        //Arrange
        var core = _boss.Parts[0];

        while (_boss.Parts.Count > 2)
            Destroy(_boss.Parts[^1]);

        //Act
        var hit = _boss.Hit(_boss.PositionOf(core), ShotRadius, out var part);

        //Assert
        hit.Should().Be(BossHit.Shielded);
        part.Should().BeSameAs(core);
        core.Health.Should().Be(56);
    }

    [Fact]
    public void A_part_is_destroyed_by_its_last_hit_and_the_others_keep_their_places()
    {
        //Arrange
        var left = _boss.Parts[3];
        var right = _boss.Parts[4];

        for (int i = 0; i < 17; i++)
            _boss.Hit(_boss.PositionOf(left), ShotRadius, out _).Should().Be(BossHit.Damaged);

        //Act
        var last = _boss.Hit(_boss.PositionOf(left), ShotRadius, out var part);

        //Assert
        last.Should().Be(BossHit.Destroyed);
        part.Should().BeSameAs(left);
        _boss.Parts.Should().NotContain(left);
        _boss.PositionOf(right).Should().Be(_boss.Position + new Vector2(170, -22));
        _boss.Hit(_boss.PositionOf(left), ShotRadius, out _).Should().Be(BossHit.None);
    }

    [Fact]
    public void The_ship_is_destroyed_with_its_reactor()
    {
        //Arrange
        while (_boss.Parts.Count > 1)
            Destroy(_boss.Parts[^1]);

        bool exposed = _boss.IsCoreExposed;

        //Act
        Destroy(_boss.Parts[0]);

        //Assert
        exposed.Should().BeTrue();
        _boss.IsDestroyed.Should().BeTrue();
        _boss.Health.Should().Be(0);
    }

    [Fact]
    public void The_reactor_fires_only_when_it_is_exposed()
    {
        //Arrange
        var core = _boss.Parts[0];
        var before = _boss.GunParts().ToList();

        while (_boss.Parts.Count > 1)
            Destroy(_boss.Parts[^1]);

        //Act
        var after = _boss.GunParts().ToList();

        //Assert
        before.Should().HaveCount(4);
        before.Should().NotContain(core);
        after.Should().Equal(core);
    }

    [Fact]
    public void The_ship_does_not_fire_before_it_has_arrived()
    {
        //Arrange
        float firstShot = 0;

        //Act
        while (firstShot == 0 && _boss.Age < 10)
        {
            _boss.Advance(Step);

            if (_boss.TryFire())
                firstShot = _boss.Age;
        }

        //Assert
        firstShot.Should().BeInRange(3f, 3.1f);
        _boss.TryFire().Should().BeFalse();
    }

    [Fact]
    public void Advance_reports_how_far_the_ship_has_moved()
    {
        //Arrange
        var position = _boss.Position;

        //Act
        for (int i = 0; i < 1200; i++)
            position += _boss.Advance(Step);

        //Assert
        Vector2.Distance(position, _boss.Position).Should().BeLessThan(0.1f);
        _boss.Position.Y.Should().BeInRange(150, 250);
        _boss.Position.X.Should().BeInRange(Playfield.Width / 2f - 138, Playfield.Width / 2f + 138);
    }

    private void Destroy(BossPart part)
    {
        while (_boss.Parts.Contains(part))
            _boss.Hit(_boss.PositionOf(part), ShotRadius, out _);
    }
}
