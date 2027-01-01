using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using StarSiege.Brix.Art;
using StarSiege.Brix.Game;

namespace StarSiege.Brix; //was previously: Gondwana.Demos.StarSiege;

public sealed partial class StarSiegeGameHost
{
    private void UpdateWaves(float dt)
    {
        switch (_waves.Advance(dt, _enemies.Count, out int index))
        {
            case WaveEvent.SpawnEnemy:
                SpawnEnemy(index);
                break;
            case WaveEvent.SpawnBoss:
                SpawnBoss();
                break;
        }
    }

    private void SpawnEnemy(int index)
    {
        var enemy = new Enemy(_waves.Wave, index, 1.1f + Random.Shared.NextSingle());
        enemy.Sprite = CreateSprite(enemy.Kind, enemy.Position, enemy.Size, 30);
        _enemies.Add(enemy);
    }

    private void UpdateEnemies(float dt)
    {
        for (int i = _enemies.Count - 1; i >= 0; i--)
        {
            Enemy enemy = _enemies[i];
            enemy.Advance(dt);
            Place(enemy.Sprite, enemy.Position);

            if (enemy.TryFire())
            {
                Vector2 aim = AimAtPlayer(enemy.Position, 200 + _waves.Wave * 13);
                Fire(enemy.Position, aim, false);

                if (enemy.Kind == 3)
                {
                    Fire(enemy.Position, Rotate(aim, 0.25f), false);
                    Fire(enemy.Position, Rotate(aim, -0.25f), false);
                }
            }

            if (Playfield.Touches(enemy.Position, enemy.Radius, _playerPosition, PlayerRadius))
            {
                HitPlayer();

                if (_phase == MissionPhase.Defeat)
                    return;

                DestroyEnemy(i, false);
            }
            else if (enemy.HasLeft)
            {
                RemoveSprite(enemy.Sprite);
                _enemies.RemoveAt(i);
            }
        }
    }

    private void DestroyEnemy(int index, bool awardScore)
    {
        Enemy enemy = _enemies[index];
        Explode(enemy.Position, false);
        RemoveSprite(enemy.Sprite);
        _enemies.RemoveAt(index);

        if (awardScore)
            _score += enemy.Score;
    }

    private void SpawnBoss()
    {
        _boss = new Dreadnought();
        _bossSprites = new CompositeSprite();

        foreach (BossPart part in _boss.Parts)
        {
            part.Sprite = CreateSprite(part.Frame, _boss.PositionOf(part), part.Size, part.Core ? 36 : 35);
            _bossSprites.Add(part.Sprite);
        }
    }

    private void RemoveBoss()
    {
        if (_boss is not null)
        {
            foreach (BossPart part in _boss.Parts)
                RemoveSprite(part.Sprite);
        }

        _boss = null;
        _bossSprites = null;
    }

    private void UpdateBoss(float dt)
    {
        if (_boss is null || _boss.IsDestroyed)
            return;

        //The parts are one composite sprite: one call moves all that are left of them, in tiles.
        _bossSprites!.Translate(_boss.Advance(dt) / TileSize);

        if (_boss.TryFire())
        {
            bool exposed = _boss.IsCoreExposed;

            foreach (BossPart part in _boss.GunParts())
            {
                Vector2 origin = _boss.PositionOf(part) + new Vector2(0, part.Radius / 2);
                Vector2 aim = AimAtPlayer(origin, exposed ? 275 : 225);
                Fire(origin, aim, false);
                Fire(origin, Rotate(aim, -0.28f), false);
                Fire(origin, Rotate(aim, 0.28f), false);

                if (exposed)
                {
                    Fire(origin, Rotate(aim, -0.56f), false);
                    Fire(origin, Rotate(aim, 0.56f), false);
                }
            }
        }

        foreach (BossPart part in _boss.Parts)
        {
            if (Playfield.Touches(_boss.PositionOf(part), part.Radius, _playerPosition, PlayerRadius))
                HitPlayer();
        }
    }

    private void Fire(Vector2 position, Vector2 velocity, bool friendly)
    {
        Sprite sprite = CreateSprite(
            friendly ? StarSiegeArt.PlayerShotFrame : StarSiegeArt.EnemyShotFrame, position, friendly ? 10 : 14, 50);
        _shots.Add(new Shot(sprite, position, velocity, friendly));
    }

    private Vector2 AimAtPlayer(Vector2 origin, float speed)
    {
        Vector2 difference = _playerPosition - origin;
        return difference.LengthSquared() > 0.001f ? Vector2.Normalize(difference) * speed : new Vector2(0, speed);
    }

    private static Vector2 Rotate(Vector2 v, float radians) =>
        new(v.X * MathF.Cos(radians) - v.Y * MathF.Sin(radians),
            v.X * MathF.Sin(radians) + v.Y * MathF.Cos(radians));

    private void UpdateShots(float dt)
    {
        if (_phase != MissionPhase.Playing)
            return;

        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            Shot shot = _shots[i];
            shot.Position += shot.Velocity * dt;
            bool expired = shot.Position.X < -20 || shot.Position.X > Playfield.Width + 20 ||
                shot.Position.Y < -20 || shot.Position.Y > Playfield.Height + 20;

            if (!expired && shot.Friendly)
            {
                expired = HitEnemyOrBoss(shot.Position);
            }
            else if (!expired && Playfield.Touches(shot.Position, 6, _playerPosition, PlayerRadius))
            {
                HitPlayer();
                expired = true;
            }

            if (expired)
            {
                RemoveSprite(shot.Sprite);
                _shots.RemoveAt(i);
            }
            else
            {
                Place(shot.Sprite, shot.Position);
            }

            if (_phase == MissionPhase.Defeat || _boss is { IsDestroyed: true })
                return;
        }
    }

    private bool HitEnemyOrBoss(Vector2 position)
    {
        const float ShotRadius = 5;

        for (int i = _enemies.Count - 1; i >= 0; i--)
        {
            Enemy enemy = _enemies[i];

            if (!Playfield.Touches(position, ShotRadius, enemy.Position, enemy.Radius))
                continue;

            enemy.Health--;
            Burst(position, GfxColors.Gold, 7, 75, 0.25f, 4);

            if (enemy.Health == 0)
                DestroyEnemy(i, true);

            return true;
        }

        if (_boss is null)
            return false;

        switch (_boss.Hit(position, ShotRadius, out BossPart? part))
        {
            case BossHit.Shielded:
                Burst(position, GfxColors.DeepSkyBlue, 12, 95, 0.3f, 5);
                return true;
            case BossHit.Damaged:
                Burst(position, GfxColors.Orange, 9, 90, 0.3f, 4);
                return true;
            case BossHit.Destroyed:
                Burst(position, GfxColors.Orange, 9, 90, 0.3f, 4);
                DestroyBossPart(_boss, part!);
                return true;
            default:
                return false;
        }
    }

    private void DestroyBossPart(Dreadnought boss, BossPart part)
    {
        Explode(boss.PositionOf(part), true);
        RemoveSprite(part.Sprite); //It leaves the composite sprite when it is disposed.
        _score += part.Score;

        if (part.Core)
        {
            Explode(boss.Position + new Vector2(-45, 35), true);
            Explode(boss.Position + new Vector2(45, -35), true);
        }
    }

    private void HitPlayer()
    {
        if (_invulnerable > 0 || _phase != MissionPhase.Playing)
            return;

        Explode(_playerPosition, true);
        _lives--;

        if (_lives == 0)
        {
            _player.Visible = false;
            _phase = MissionPhase.Defeat;
            return;
        }

        _invulnerable = 2.0f;
        _playerPosition = PlayerStart;
        Place(_player, _playerPosition);
    }
}
