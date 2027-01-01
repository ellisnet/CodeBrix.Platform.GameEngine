using Campfire.Brix.Game.Play;
using CodeBrix.GraphicsCore.Graphics3D;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Campfire.Brix.Rendering;

/// <summary>What glows by itself: flames, sparks and smoke, the fireflies at the wood, the lights over friends, the stars.</summary>
internal sealed class NightEffects : IDisposable
{
    private const float WoodSeenFrom = 34f;
    private const float PillarDistance = 9f;
    private static readonly Vector3 FireColor = new(1f, 0.5f, 0.16f);
    private static readonly Vector3 FireflyColor = new(0.65f, 1f, 0.25f);

    private readonly GlowLayer _glows;
    private readonly ParticleSystem _flames;
    private readonly ParticleSystem _torchFlames;
    private readonly ParticleSystem _sparks;
    private readonly ParticleSystem _smoke;
    private readonly Glow[] _stars;
    private readonly List<Vector3> _torches = [];

    /// <summary>Creates the effects.</summary>
    /// <param name="graphics">The context.</param>
    public NightEffects(GraphicsContext graphics)
    {
        _glows = new GlowLayer(graphics, 512);
        _glows.NearFade = new GlowNearFade();
        _stars = CreateStars();

        _flames = graphics.CreateParticleSystem(new ParticleSystemOptions { Capacity = 256, Seed = 3, Blend = GlowBlend.Transparent, Label = "flames" });
        SetFlame(_flames.Settings);
        _flames.Emitter.Shape = EmitterShape.Cone(0.3f, 0.12f);
        _flames.Emitter.Position = new Vector3(0f, 0.25f, 0f);

        _torchFlames = graphics.CreateParticleSystem(new ParticleSystemOptions { Capacity = 256, Seed = 5, Blend = GlowBlend.Transparent, Label = "torch flames" });
        SetFlame(_torchFlames.Settings);
        _torchFlames.Settings.SizeAtBirth = 0.3f;
        _torchFlames.Settings.SizeAtDeath = 0.06f;
        _torchFlames.Emitter.Rate = 0f;

        _sparks = graphics.CreateParticleSystem(new ParticleSystemOptions { Capacity = 256, Seed = 7, Label = "sparks" });
        _sparks.Emitter.Shape = EmitterShape.Cone(0.3f, 0.4f);
        _sparks.Emitter.Position = new Vector3(0f, 0.5f, 0f);
        _sparks.Emitter.SpeedMin = 1.2f;
        _sparks.Emitter.SpeedMax = 3f;
        _sparks.Emitter.LifetimeMin = 0.9f;
        _sparks.Emitter.LifetimeMax = 2.2f;
        _sparks.Settings.Acceleration = new Vector3(0.25f, 0.5f, 0.1f);
        _sparks.Settings.Drag = 0.5f;
        _sparks.Settings.SizeAtBirth = 0.06f;
        _sparks.Settings.SizeAtDeath = 0.02f;
        _sparks.Settings.ColorAtBirth = new Vector3(1f, 0.7f, 0.3f);
        _sparks.Settings.ColorAtDeath = new Vector3(1f, 0.25f, 0.05f);
        _sparks.Settings.Intensity = 7f;
        _sparks.Stretch = new ParticleStretch();

        _smoke = graphics.CreateParticleSystem(new ParticleSystemOptions { Capacity = 128, Seed = 11, Blend = GlowBlend.Transparent, Label = "smoke" });
        _smoke.Emitter.Shape = EmitterShape.Sphere(0.2f);
        _smoke.Emitter.Position = new Vector3(0f, 0.9f, 0f);
        _smoke.Emitter.Spread = 0.2f;
        _smoke.Emitter.SpeedMin = 0.6f;
        _smoke.Emitter.SpeedMax = 1f;
        _smoke.Emitter.LifetimeMin = 3f;
        _smoke.Emitter.LifetimeMax = 5f;
        _smoke.Settings.Acceleration = new Vector3(0.2f, 0.05f, 0.05f);
        _smoke.Settings.SizeAtBirth = 0.5f;
        _smoke.Settings.SizeAtDeath = 2.2f;
        _smoke.Settings.ColorAtBirth = new Vector3(0.10f, 0.10f, 0.12f);
        _smoke.Settings.ColorAtDeath = new Vector3(0.05f, 0.06f, 0.09f);
        _smoke.Settings.OpacityAtBirth = 0.4f;
        _smoke.Settings.OpacityAtDeath = 0f;
    }

    /// <summary>Puts a flame on each torch.</summary>
    /// <param name="flames">Where the flames are.</param>
    public void PlaceTorches(IReadOnlyList<Vector3> flames)
    {
        while (_torchFlames.EmitterCount > 1)
            _torchFlames.RemoveEmitter(1);
        _torches.Clear();
        _torches.AddRange(flames);
        foreach (Vector3 flame in flames)
        {
            _torchFlames.AddEmitter(new ParticleEmitter
            {
                Shape = EmitterShape.Cone(0.07f, 0.1f),
                Position = flame,
                Rate = 26f,
                SpeedMin = 0.5f,
                SpeedMax = 1f,
                LifetimeMin = 0.35f,
                LifetimeMax = 0.7f,
            });
        }
    }

    /// <summary>Lets sparks fly up from the campfire: wood was put on it.</summary>
    public void ThrowSparks() => _sparks.Burst(90);

    /// <summary>Moves the particles. Once for each picture, before its first pass.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="seconds">The time since the last picture; 0 while the game stands still.</param>
    /// <param name="fire">The strength of the campfire.</param>
    public void Update(GraphicsFrame frame, float seconds, float fire)
    {
        bool burns = fire > 0f;
        _flames.Emitter.Rate = burns ? 60f + (120f * fire) : 0f;
        _flames.Emitter.Shape = EmitterShape.Cone(0.1f + (0.3f * fire), 0.1f);
        _flames.Emitter.SpeedMin = 0.45f + (1.3f * fire);
        _flames.Emitter.SpeedMax = 0.8f + (2.8f * fire);
        _flames.Emitter.LifetimeMin = 0.4f + (0.25f * fire);
        _flames.Emitter.LifetimeMax = 0.6f + (0.55f * fire);
        _flames.Settings.SizeAtBirth = 0.26f + (0.55f * fire);
        _flames.Settings.SizeAtDeath = 0.05f + (0.08f * fire);
        _sparks.Emitter.Rate = burns ? 3f + (24f * fire) : 0f;

        // A weak fire smokes, and a fire that went out smokes most.
        _smoke.Emitter.Rate = burns ? 5f + (9f * (1f - fire)) : 22f;

        _flames.Update(frame, seconds);
        _torchFlames.Update(frame, seconds);
        _sparks.Update(frame, seconds);
        _smoke.Update(frame, seconds);
    }

    /// <summary>Draws everything, over the models and the sky.</summary>
    /// <param name="pass">The pass of the scene.</param>
    /// <param name="camera">The camera.</param>
    /// <param name="lighting">The lights, for the smoke.</param>
    /// <param name="state">The game.</param>
    /// <param name="time">The clock of the effects, in seconds.</param>
    /// <param name="lantern">Where the lantern is.</param>
    public void Draw(RenderPass pass, Camera camera, SceneLighting lighting, GameSnapshot state, float time, Vector3 lantern)
    {
        _glows.Begin(pass, camera, time);
        _glows.AddAll(_stars);
        DrawMoon(camera);
        DrawCampfire(camera, state.Fire, time);
        foreach (Vector3 torch in _torches)
        {
            _glows.Add(new Glow(torch, 1.5f, FireColor, 0.22f));
            _glows.AddOriented(new Glow(new Vector3(torch.X, 0.03f, torch.Z), 4f, FireColor, 0.05f), GlowFacing.Flat(Vector3.UnitY, 1f));
        }

        _glows.Add(new Glow(lantern, 0.75f, new Vector3(1f, 0.78f, 0.42f), 0.9f));
        DrawFireflies(state, time);
        foreach (FriendSnapshot friend in state.Friends)
            DrawFriendLight(camera, friend, time);
        _glows.End();

        _smoke.DrawLit(pass, camera, lighting);
        _flames.Draw(pass, camera);
        _torchFlames.Draw(pass, camera);
        _sparks.Draw(pass, camera);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _glows.Dispose();
        _flames.Dispose();
        _torchFlames.Dispose();
        _sparks.Dispose();
        _smoke.Dispose();
    }

    private static void SetFlame(ParticleSettings settings)
    {
        settings.Acceleration = new Vector3(0f, 1.2f, 0f);
        settings.Drag = 0.4f;
        settings.ColorAtBirth = new Vector3(1f, 0.68f, 0.13f);
        settings.ColorAtDeath = new Vector3(0.85f, 0.1f, 0.01f);
        settings.OpacityAtBirth = 0.75f;
        settings.OpacityAtDeath = 0.5f;
        settings.Intensity = 1.5f;
        settings.FadeOut = 0.5f;
    }

    private static Glow[] CreateStars()
    {
        var random = new Random(12);
        var stars = new Glow[420];
        for (int index = 0; index < stars.Length; index++)
        {
            float heading = random.NextSingle() * MathF.Tau;
            float height = 0.06f + (random.NextSingle() * 0.85f);
            float across = MathF.Sqrt(1f - (height * height));
            Vector3 direction = new(MathF.Sin(heading) * across, height, MathF.Cos(heading) * across);
            float brightness = 0.5f + (random.NextSingle() * random.NextSingle() * 2f);
            stars[index] = new Glow(direction * 230f, 1.3f + (brightness * 0.7f), new Vector3(0.8f, 0.88f, 1f), brightness);
        }

        return stars;
    }

    private void DrawMoon(Camera camera)
    {
        // The moon goes with the camera, as everything does that is very far away.
        Vector3 moon = camera.Position - (NightLighting.MoonDirection * 220f);
        _glows.Add(new Glow(moon, 26f, new Vector3(0.75f, 0.85f, 1f), 1.4f));
        _glows.Add(new Glow(moon, 90f, new Vector3(0.35f, 0.5f, 0.9f), 0.12f));
    }

    private void DrawCampfire(Camera camera, float fire, float time)
    {
        if (fire <= 0f)
            return;

        float flicker = 1f + (0.1f * MathF.Sin(time * 9f)) + (0.06f * MathF.Sin(time * 17f));
        _glows.Add(new Glow(new Vector3(0f, 0.9f, 0f), 2.2f + (4.2f * fire), FireColor, 0.16f * flicker));

        // The shine over the trees that shows the way home from everywhere. At the camp nobody needs it.
        float away = Math.Clamp((new Vector2(camera.Position.X, camera.Position.Z).Length() - 11f) / 12f, 0f, 1f);
        DrawPillar(camera, new Vector3(0f, 7f, 0f), 3f + (3f * fire), 12f + (16f * fire), FireColor, away * (0.12f + (0.2f * fire)));
    }

    private void DrawFireflies(GameSnapshot state, float time)
    {
        for (int index = 0; index < state.Wood.Count; index++)
        {
            Vector2 wood = state.Wood[index];
            if (Vector2.Distance(wood, state.Fox.Position) > WoodSeenFrom)
                continue;

            _glows.AddOriented(new Glow(SceneBuilder.At(wood, 0.04f), 2.2f, FireflyColor, 0.12f), GlowFacing.Flat(Vector3.UnitY, 1f));
            for (int fly = 0; fly < 4; fly++)
            {
                float own = (index * 2.4f) + (fly * 1.7f);
                Vector3 place = SceneBuilder.At(wood, 0.75f + (0.35f * MathF.Sin((time * 1.1f) + (own * 1.9f))))
                    + new Vector3(0.65f * MathF.Sin((time * 0.7f) + own), 0f, 0.65f * MathF.Cos((time * 0.9f) + (own * 1.3f)));
                float blink = 0.45f + (0.55f * MathF.Max(0f, MathF.Sin((time * 2.1f) + (own * 3f))));
                _glows.Add(new Glow(place, 0.2f, FireflyColor, 4f * blink));
            }
        }
    }

    private void DrawFriendLight(Camera camera, FriendSnapshot friend, float time)
    {
        if (friend.State != FriendState.Lost)
            return;

        Vector3 color = FriendColors.Of(friend.Kind);
        Vector2 place = friend.Pose.Position;
        _glows.AddOriented(new Glow(SceneBuilder.At(place, 0.04f), 2.6f, color, 0.13f + (0.05f * MathF.Sin(time * 2f))), GlowFacing.Flat(Vector3.UnitY, 1f));
        if (friend.Light <= 0f)
            return;

        // An answer: a pillar of light, higher than the trees.
        DrawPillar(camera, SceneBuilder.At(place, 9f), 1.8f, 26f, color, 0.8f * friend.Light);
        _glows.Add(new Glow(SceneBuilder.At(place, 1f), 4f, color, 0.6f * friend.Light));
    }

    // A pillar shows through the trees. It is drawn smaller and nearer in just the same direction, so that it looks
    // the same but stands in front of them; the fox is nearer still.
    private void DrawPillar(Camera camera, Vector3 place, float width, float height, Vector3 color, float intensity)
    {
        Vector3 way = place - camera.Position;
        float scale = MathF.Min(1f, PillarDistance / way.Length());
        _glows.AddOriented(
            new Glow(camera.Position + (way * scale), 1f, color, intensity),
            GlowFacing.Fixed(Across(camera) * (width * scale), Vector3.UnitY * (height * scale)));
    }

    private static Vector3 Across(Camera camera)
    {
        Vector3 view = camera.Target - camera.Position;
        return Vector3.Normalize(new Vector3(-view.Z, 0f, view.X));
    }
}
