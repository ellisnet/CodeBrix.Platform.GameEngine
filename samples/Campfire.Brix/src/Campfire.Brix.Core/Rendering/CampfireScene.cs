using Campfire.Brix.Game.Forest;
using Campfire.Brix.Game.Play;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Campfire.Brix.Rendering;

/// <summary>
/// The game as a 3D scene: the forest at night, the animals, and every light in it. It knows the game only through the
/// steps of a feed, which it draws a little behind and between two of them.
/// </summary>
public sealed class CampfireScene : GameScene3D
{
    private static readonly Color4 LanternColor = new(1f, 0.82f, 0.55f);

    private readonly StepFeed<GameSnapshot> _feed;
    private readonly List<SceneObject> _wood = [];
    private readonly Character3D _fox = new(GameModels.Animal("fox")) { Height = 1.05f };
    private readonly Character3D[] _friends;

    // The wood lies across the back of the fox, two pieces side by side and the third on them.
    private readonly SceneObject[] _carriedWood = [CreateWood(0.24f), CreateWood(0.24f), CreateWood(0.24f)];

    private readonly FireEffect _campfire = new(Vector3.Zero) { Smoke = new SmokeEffect(new Vector3(0f, 0.9f, 0f)) };
    private readonly FireEffect _torches = FireEffect.Torches();
    private readonly DriftingLightsEffect _fireflies = new() { VisibleDistance = 43f };
    private readonly LightPillarEffect[] _friendLights;

    // The shine over the trees that shows the way home from everywhere. At the camp nobody needs it.
    private readonly LightPillarEffect _campfireShine = new(Vector3.Zero)
    {
        Color = new Vector3(1f, 0.5f, 0.16f), MiddleHeight = 7f, HiddenWithin = 11f, FootGlowStrength = 0f, GroundGlowStrength = 0f,
    };

    private readonly DriftingLightsEffect _lanternShine = new(Vector3.Zero)
    {
        Color = new Vector3(1f, 0.78f, 0.42f), Strength = 0.9f, Size = 0.75f,
        LightsPerPlace = 1, Radius = 0f, Height = 0f, HeightRange = 0f, BlinkDepth = 0f, GroundGlowStrength = 0f,
    };

    // The lantern is a glow around the fox and a beam with shadows. A weak light on the side of the camera lets the
    // player see the back of the fox.
    private readonly PointLight _fill = new(Vector3.Zero, new Color4(1f, 0.93f, 0.85f), 2.8f, 6f);
    private readonly PointLight _lanternGlow = new(Vector3.Zero, LanternColor, 2.4f, 7f);
    private readonly SpotLight _lanternBeam = new(Vector3.Zero, Vector3.UnitZ, LanternColor, 0f, 1f, 0.2f, 0.5f) { CastsShadows = true };

    private ForestLayout _forest;
    private ModelSource _ground;
    private float _beam = 1f;

    /// <summary>Creates the scene.</summary>
    /// <param name="feed">Where the steps of the game come from.</param>
    public CampfireScene(StepFeed<GameSnapshot> feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        _feed = feed;
        Mood = LightMood.Night;
        Lighting.SpotShadows = new SpotShadowSettings { MapSize = ShadowMapSize.Size1024, Softness = 9 };
        Lighting.LocalLights.AddRange([_fill, _lanternGlow, _lanternBeam]);
        FollowCamera = new FollowCamera();

        _fox.Carry(new SceneObject(GameModels.Lantern) { CastsShadows = false }, new Vector3(0.42f, 0.5f, 0.72f));
        _fox.Carry(_carriedWood[0], new Vector3(0f, 0.86f, -0.02f), MathF.PI / 2f);
        _fox.Carry(_carriedWood[1], new Vector3(0f, 0.86f, -0.24f), MathF.PI / 2f);
        _fox.Carry(_carriedWood[2], new Vector3(0f, 1.06f, -0.13f), MathF.PI / 2f);

        AnimalKind[] kinds = Enum.GetValues<AnimalKind>();
        _friends = [.. kinds.Select(kind => new Character3D(GameModels.Friend(kind)) { Height = 0.95f })];
        _friendLights = [.. kinds.Select(kind => new LightPillarEffect(Vector3.Zero) { Color = FriendColors.Of(kind) })];

        _torches.MostLights = 16;
        SceneEffect[] effects = [new SkyLightsEffect { Twinkle = 0f }, _campfireShine, _lanternShine, _fireflies, .. _friendLights, _campfire, _torches];
        foreach (SceneEffect effect in effects)
            AddEffect(effect);
    }

    /// <inheritdoc />
    protected override void OnUpdate(float seconds)
    {
        StepPair<GameSnapshot> steps = _feed.Newest;
        GameSnapshot state = steps.Current;
        if (!ReferenceEquals(_forest, state.Forest))
            Plant(state.Forest);

        // While the instructions are open during a game, the picture stands still too.
        IsPaused = state.Phase == GamePhase.Help;
        float amount = steps.AmountNow();
        _fox.MoveBetween(steps.Previous.Fox, state.Fox, amount);
        _fox.IsRunning = state.IsRunning;
        PlaceCamera(steps, amount);
        for (int index = 0; index < _friends.Length; index++)
            PlaceFriend(_friends[index], _friendLights[index], steps.Previous.Friends[index], state.Friends[index], state, amount);
        PlaceWood(state);
        BurnFire(state);
        _beam = float.Lerp(_beam, state.IsRunning ? 0f : 1f, MathF.Min(1f, seconds * 3f));
    }

    /// <inheritdoc />
    protected override void OnPrepare(GraphicsFrame frame, float seconds)
    {
        _fill.Position = _fox.Position + (Vector3.Normalize(Camera.Position - _fox.Position) * 2.3f) + new Vector3(0f, 1.7f, 0f);
        Vector3 lantern = _fox.PointAt(new Vector3(0.42f, 0.62f, 0.72f));
        _lanternShine.Places[0] = lantern;
        _lanternGlow.Position = lantern + new Vector3(0f, 0.9f, 0f);
        _lanternBeam.Position = lantern;
        _lanternBeam.Direction = Headings.At(Headings.Direction(_fox.Heading), -0.13f);
        _lanternBeam.Intensity = float.Lerp(34f, 80f, _beam);
        _lanternBeam.Range = float.Lerp(15f, 26f, _beam);
    }

    private static SceneObject CreateWood(float height) => new(GameModels.Prop("tree-log-small")) { Height = height };

    private void PlaceCamera(StepPair<GameSnapshot> steps, float amount)
    {
        GamePhase phase = steps.Current.Phase;
        FollowCamera.Target = _fox.Position;
        FollowCamera.Heading = Headings.Between(steps.Previous.CameraHeading, steps.Current.CameraHeading, amount);
        FollowCamera.Pitch = float.Lerp(steps.Previous.CameraPitch, steps.Current.CameraPitch, amount);
        FollowCamera.Distance = 6.6f;
        FollowCamera.LookAtHeight = 1.25f;

        // Nobody plays: the camera goes slowly round the campfire.
        FollowCamera.IsOrbiting = phase is GamePhase.Introduction or GamePhase.Won;
        if (FollowCamera.IsOrbiting)
        {
            FollowCamera.Target = Vector3.Zero;
            FollowCamera.Pitch = 0.3f;
            FollowCamera.Distance = 9f;
            FollowCamera.LookAtHeight = 1f;
        }

        // The end screen covers the lower half of the picture.
        if (phase is GamePhase.Won or GamePhase.Lost)
            FollowCamera.LookAtHeight -= 2f;
    }

    private static void PlaceFriend(Character3D friend, LightPillarEffect light, FriendSnapshot before, FriendSnapshot now, GameSnapshot state, float amount)
    {
        friend.MoveBetween(before.Pose, now.Pose, amount);
        friend.Clip = now.State switch
        {
            _ when now.Pose.Speed > 0.3f => null,
            FriendState.Home when now.SecondsAtHome < 6f || state.Phase == GamePhase.Won => "dance",
            FriendState.Lost when now.Light > 0.05f => "gesture-positive",
            _ => null,
        };

        // An answer is a pillar of light, higher than the trees.
        light.IsEnabled = now.State == FriendState.Lost;
        light.Places[0] = friend.Position;
        light.Strength = 0.8f * now.Light;
    }

    private void PlaceWood(GameSnapshot state)
    {
        for (int piece = 0; piece < _carriedWood.Length; piece++)
            _carriedWood[piece].IsVisible = piece < state.WoodCarried;

        _fireflies.Places.Clear();
        for (int piece = 0; piece < _wood.Count; piece++)
        {
            _wood[piece].IsVisible = piece < state.Wood.Count;
            if (!_wood[piece].IsVisible)
                continue;

            _wood[piece].Place = state.Wood[piece];
            _wood[piece].Heading = state.Wood[piece].X * 3f;
            _fireflies.Places.Add(_wood[piece].Position);
        }
    }

    // The fire grows and shrinks softly, whatever happens in the game, but it goes out at once.
    private void BurnFire(GameSnapshot state)
    {
        float fire = state.Fire;
        if (fire > _campfire.CurrentStrength + 0.05f && state.Phase == GamePhase.Playing)
            _campfire.ThrowSparks();
        _campfire.Strength = fire;
        _campfire.StrengthSpeed = fire > 0f ? 3f : float.PositiveInfinity;

        // A weak fire smokes, and a fire that went out smokes most.
        _campfire.Smoke.PuffsPerSecond = fire > 0f ? 5f + (9f * (1f - _campfire.CurrentStrength)) : 22f;
        _campfireShine.IsEnabled = fire > 0f;
        _campfireShine.Strength = 0.12f + (0.2f * fire);
        _campfireShine.Width = 3f + (3f * fire);
        _campfireShine.Height = 12f + (16f * fire);
    }

    private void Plant(ForestLayout forest)
    {
        if (_ground is not null)
            Models.Release(_ground);
        _forest = forest;
        _ground = GameModels.Ground(forest);
        Objects.Clear();
        Objects.Add(_fox);
        Objects.AddRange(_friends);
        Objects.Add(new SceneObject(_ground) { IsBackground = true, NeverCull = true, CastsShadows = false });

        _wood.Clear();
        _wood.AddRange(forest.Wood.Select(_ => CreateWood(0.34f)));
        Objects.AddRange(_wood);

        var random = new Random(forest.Seed);
        foreach (Obstacle obstacle in forest.Obstacles)
        {
            SceneObject thing = Add(GameModels.Obstacle(obstacle.Kind), obstacle.Position, obstacle.Height, obstacle.Heading, CameraClearance.Fade);
            if (obstacle.Kind is ObstacleKind.Tree or ObstacleKind.TallTree or ObstacleKind.AutumnTree)
                thing.Tint = Vector3.One * (0.75f + (random.NextSingle() * 0.4f));
            if (obstacle.Kind is ObstacleKind.Campfire or ObstacleKind.Torch)
                thing.Clearance = CameraClearance.None;

            // The stones and the logs stand in the middle of the light: darker ones keep their colours there.
            if (obstacle.Kind == ObstacleKind.Campfire)
                thing.Tint = Vector3.One * 0.3f;
        }

        PlantTheEdge(random);
        PlantGrass(random);
        Add(GameModels.Prop("bedroll"), new Vector2(3.1f, 5.1f), 0.22f, 1.2f, CameraClearance.HideWhenNear);
        _torches.Places.Set([.. forest.Torches.Select(torch => Headings.At(torch, 1.55f))]);
    }

    // Behind the edge nobody walks: the trees stand so near to each other that they are a wall.
    private void PlantTheEdge(Random random)
    {
        for (int ring = 0; ring < 3; ring++)
        {
            float distance = _forest.Radius + 0.9f + (ring * 2.6f);
            int count = (int)(MathF.Tau * distance / 2.5f);
            for (int index = 0; index < count; index++)
            {
                float heading = (index + (random.NextSingle() * 0.5f) + (ring * 0.5f)) * MathF.Tau / count;
                Vector2 place = Headings.Direction(heading) * (distance + (random.NextSingle() * 1.2f));
                Add(GameModels.Prop(index % 3 == 0 ? "tree" : "tree-tall"), place, 5.5f + (random.NextSingle() * 2.5f), heading * 5f, CameraClearance.Fade)
                    .Tint = Vector3.One * 0.7f;
            }
        }
    }

    private void PlantGrass(Random random)
    {
        for (int index = 0; index < 420; index++)
        {
            Vector2 place = Headings.Direction(random.NextSingle() * MathF.Tau) * MathF.Sqrt(float.Lerp(8f * 8f, _forest.Radius * _forest.Radius, random.NextSingle()));
            Add(GameModels.Prop(index % 3 == 0 ? "grass-large" : "grass"), place, 0.3f + (random.NextSingle() * 0.3f), index, CameraClearance.HideWhenNear)
                .CastsShadows = false;
        }
    }

    private SceneObject Add(ModelSource model, Vector2 place, float height, float heading, CameraClearance clearance)
    {
        var thing = new SceneObject(model) { Place = place, Height = height, Heading = heading, Clearance = clearance };
        Objects.Add(thing);
        return thing;
    }
}
