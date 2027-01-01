using Campfire.Brix.Game.Forest;
using Campfire.Brix.Game.Play;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.WebGpu.Native;
using CodeBrix.Platform.GameEngine.Timers;
using CodeBrix.Platform.UI.Graphics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Campfire.Brix.Rendering;

/// <summary>
/// Draws the game. It runs on the thread of the page and knows the game only through the steps of a
/// <see cref="SceneFeed"/>, which it draws a little behind and between two of them. The scene is drawn in high
/// dynamic range at a size of its own, gets its bloom, and is then tone mapped into the view.
/// </summary>
public sealed class CampfireSceneRenderer : GraphicsSceneRenderer
{
    private const float FoxHeight = 1.05f;
    private const float FriendHeight = 0.95f;
    private const float CameraDistance = 6.6f;
    private const float NearestToCamera = 3.2f;

    private readonly SceneFeed _feed;
    private readonly PictureScale _scale = new();
    private readonly Camera _camera = new() { FieldOfView = 0.95f, NearPlane = 0.2f, FarPlane = 320f };
    private static readonly AnimalKind[] Kinds = Enum.GetValues<AnimalKind>();

    private readonly List<ModelInstance> _scenery = [];
    private readonly List<ModelInstance> _fires = [];
    private readonly List<ModelInstance> _obstacles = [];
    private readonly List<ModelInstance> _wood = [];
    private readonly List<ModelInstance> _friends = [];

    private SceneModels _models;
    private NightLighting _lighting;
    private NightEffects _effects;
    private ModelRenderer _renderer;
    private SkyboxRenderer _sky;
    private BloomRenderer _bloom;
    private ToneMapper _toneMapper;
    private HeadlessRenderTarget _picture;
    private Model _ground;
    private ModelInstance _groundInstance;
    private ModelInstance _fox;
    private ModelInstance _lantern;
    private ForestLayout _forest;
    private float _time;
    private float _beam = 1f;
    private float _fire;

    /// <summary>Creates the renderer. Set it as the renderer of a view before the view is loaded.</summary>
    /// <param name="feed">Where the steps of the game come from.</param>
    public CampfireSceneRenderer(SceneFeed feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        _feed = feed;
    }

    /// <summary>Gets the size of the 3D picture as a part of the size of the view; it adapts to the speed of the machine.</summary>
    public float Scale => _scale.Scale;

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics)
    {
        _models = new SceneModels(graphics, Path.Combine(AppContext.BaseDirectory, "Assets"));
        _lighting = new NightLighting(graphics);
        _effects = new NightEffects(graphics);
        _renderer = graphics.CreateModelRenderer();
        _renderer.FrustumCulling = true;
        _sky = graphics.CreateSkyboxRenderer();
        _bloom = graphics.CreateBloomRenderer();
        _bloom.Settings = new BloomSettings { Threshold = 1.1f, Intensity = 0.7f, Radius = 5 };
        _toneMapper = graphics.CreateToneMapper();
        _toneMapper.Operator = ToneMapOperator.AcesFitted;
        _toneMapper.Exposure = 1.25f;
        _fox = _models.Fox.CreateInstance();
        _lantern = _models.Lantern.CreateInstance();
        _lantern.CastsShadows = false;
        foreach (AnimalKind kind in Kinds)
            _friends.Add(_models.Friend(kind).CreateInstance());
    }

    /// <inheritdoc />
    protected override void OnUnload(string reason)
    {
        // The context releases what was made with it.
        _scenery.Clear();
        _fires.Clear();
        _obstacles.Clear();
        _wood.Clear();
        _friends.Clear();
        _forest = null;
        _ground = null;
        _picture = null;
        _models = null;
    }

    /// <inheritdoc />
    protected override void OnDraw(GraphicsFrame frame, float deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(frame);
        SceneStates states = _feed.Newest;
        if (states is null)
            return;

        _scale.UseWindow(frame.Target.Width, frame.Target.Height);
        _scale.Count(deltaSeconds);
        PreparePicture(frame.Target.Width, frame.Target.Height);

        GameSnapshot state = states.Current;
        if (!ReferenceEquals(_forest, state.Forest))
            Plant(state.Forest);

        float amount = states.AmountAt(HighResTimer.GetCurrentTick());
        AnimalPose fox = AnimalPose.Between(states.Previous.Fox, state.Fox, amount);

        // While the instructions are open during a game, the picture stands still too.
        float seconds = state.Phase == GamePhase.Help ? 0f : MathF.Min(deltaSeconds, 0.1f);
        _time += seconds;
        PlaceCamera(states, fox, amount);
        Vector3 lantern = PlaceFox(state, fox, seconds);
        PlaceFriends(states, amount, seconds);
        PlaceWood(state, fox);
        FadeWhatHidesTheFox(fox, seconds);
        LightTheNight(state, fox, lantern, seconds);

        _effects.Update(frame, seconds, _fire);
        using (RenderPass pass = frame.BeginRenderPass(_picture.View, Color4.Black))
        {
            _renderer.Begin(pass, _camera, _lighting.Lighting);

            // What is near goes first and the ground last: what is hidden behind something needs no shading.
            _renderer.Draw(_fox);
            _renderer.Draw(_lantern);
            DrawAll(_friends);
            DrawAll(_wood);
            DrawAll(_fires);
            DrawAll(_obstacles);
            foreach (ModelInstance thing in _scenery)
            {
                if (DistanceToCamera(thing) > NearestToCamera * NearestToCamera)
                    _renderer.Draw(thing);
            }

            _renderer.Draw(_groundInstance);
            _renderer.EndOpaque();
            _sky.Draw(pass, _camera, _lighting.Lighting);
            _effects.Draw(pass, _camera, _lighting.Lighting, state, _time, lantern);
            _renderer.EndBlended();
        }

        _bloom.Apply(frame, _picture.Color);
        using (RenderPass pass = frame.BeginRenderPass(Color4.Black))
            _toneMapper.Apply(pass, _picture.Color);
    }

    private void DrawAll(List<ModelInstance> instances)
    {
        foreach (ModelInstance instance in instances)
            _renderer.Draw(instance);
    }

    private void PreparePicture(int width, int height)
    {
        width = Math.Max(1, (int)(width * _scale.Scale));
        height = Math.Max(1, (int)(height * _scale.Scale));
        if (_picture is not null && _picture.Width == width && _picture.Height == height)
            return;

        _picture?.Dispose();
        _picture = Graphics.CreateHeadlessTargetWithSamples(width, height, 4, TextureFormat.RGBA16Float, true, TextureFormat.Depth32Float);
    }

    private void Plant(ForestLayout forest)
    {
        _forest = forest;
        _scenery.Clear();
        _fires.Clear();
        _obstacles.Clear();
        _wood.Clear();
        _ground?.Dispose();
        _ground = SceneBuilder.CreateGround(Graphics, forest);
        _groundInstance = _ground.CreateInstance();
        _groundInstance.CastsShadows = false;
        _groundInstance.NeverCull = true;

        var random = new Random(forest.Seed);
        foreach (Obstacle obstacle in forest.Obstacles)
        {
            ModelInstance instance = Place(_models.Obstacle(obstacle.Kind), obstacle.Position, obstacle.Height, obstacle.Heading);
            bool isTree = obstacle.Kind is ObstacleKind.Tree or ObstacleKind.TallTree or ObstacleKind.AutumnTree;
            if (isTree)
                instance.Tint = Vector3.One * (0.75f + (random.NextSingle() * 0.4f));

            // The stones and the logs stand in the middle of the light: darker ones keep their colours there.
            if (obstacle.Kind == ObstacleKind.Campfire)
                instance.Tint = Vector3.One * 0.3f;
            (obstacle.Kind is ObstacleKind.Campfire or ObstacleKind.Torch ? _fires : _obstacles).Add(instance);
        }

        PlantTheEdge(forest, random);
        PlantGrass(forest, random);
        ModelInstance bed = Place(_models.Prop("bedroll"), new Vector2(3.1f, 5.1f), 0.22f, 1.2f);
        _scenery.Add(bed);

        var flames = new List<Vector3>();
        foreach (Vector2 torch in forest.Torches)
            flames.Add(SceneBuilder.At(torch, 1.55f));
        _lighting.PlaceTorches(flames);
        _effects.PlaceTorches(flames);
    }

    // Behind the edge nobody walks: the trees stand so near to each other that they are a wall.
    private void PlantTheEdge(ForestLayout forest, Random random)
    {
        for (int ring = 0; ring < 3; ring++)
        {
            float distance = forest.Radius + 0.9f + (ring * 2.6f);
            int count = (int)(MathF.Tau * distance / 2.5f);
            for (int index = 0; index < count; index++)
            {
                float heading = (index + (random.NextSingle() * 0.5f) + (ring * 0.5f)) * MathF.Tau / count;
                Vector2 place = Headings.Direction(heading) * (distance + (random.NextSingle() * 1.2f));
                ModelInstance tree = Place(_models.Prop(index % 3 == 0 ? "tree" : "tree-tall"), place, 5.5f + (random.NextSingle() * 2.5f), heading * 5f);
                tree.Tint = Vector3.One * 0.7f;
                _obstacles.Add(tree);
            }
        }
    }

    private void PlantGrass(ForestLayout forest, Random random)
    {
        for (int index = 0; index < 420; index++)
        {
            Vector2 place = Headings.Direction(random.NextSingle() * MathF.Tau) * MathF.Sqrt(float.Lerp(8f * 8f, forest.Radius * forest.Radius, random.NextSingle()));
            ModelInstance grass = Place(_models.Prop(index % 3 == 0 ? "grass-large" : "grass"), place, 0.3f + (random.NextSingle() * 0.3f), index);
            grass.CastsShadows = false;
            _scenery.Add(grass);
        }
    }

    private static ModelInstance Place(Model model, Vector2 place, float height, float heading) =>
        model.CreateInstance(SceneBuilder.Standing(model, place, height, heading));

    private void PlaceCamera(SceneStates states, AnimalPose fox, float amount)
    {
        GameSnapshot state = states.Current;
        float heading = Headings.Between(states.Previous.CameraHeading, state.CameraHeading, amount);
        float pitch = float.Lerp(states.Previous.CameraPitch, state.CameraPitch, amount);
        float distance = CameraDistance;
        Vector3 target = SceneBuilder.At(fox.Position, 1.25f);
        if (state.Phase is GamePhase.Introduction or GamePhase.Won)
        {
            // Nobody plays: the camera goes slowly round the campfire.
            heading += _time * 0.07f;
            pitch = 0.3f;
            distance = 9f;
            target = new Vector3(0f, 1f, 0f);
        }

        // The end screen covers the lower half of the picture.
        if (state.Phase is GamePhase.Won or GamePhase.Lost)
            target.Y -= 2f;

        Vector3 ahead = SceneBuilder.At(Headings.Direction(heading));
        _camera.Target = target;
        _camera.Position = target - (ahead * (MathF.Cos(pitch) * distance)) + new Vector3(0f, MathF.Sin(pitch) * distance, 0f);
    }

    private Vector3 PlaceFox(GameSnapshot state, AnimalPose fox, float seconds)
    {
        _fox.World = SceneBuilder.Standing(_fox.Model, fox.Position, FoxHeight, fox.Heading);
        Animate(_fox, fox.Speed < 0.3f ? "idle" : state.IsRunning ? "run" : "walk", seconds, fox.Speed);

        // The fox carries the lantern in front of it, a little to the right.
        Vector3 lantern = SceneBuilder.At(fox.Position + (Headings.Direction(fox.Heading) * 0.72f) + (Headings.Right(fox.Heading) * 0.42f), 0.5f);
        _lantern.World = Matrix4x4.CreateTranslation(lantern);
        return lantern + new Vector3(0f, 0.12f, 0f);
    }

    private void PlaceFriends(SceneStates states, float amount, float seconds)
    {
        for (int index = 0; index < _friends.Count; index++)
        {
            FriendSnapshot friend = states.Current.Friends[index];
            AnimalPose pose = AnimalPose.Between(states.Previous.Friends[index].Pose, friend.Pose, amount);
            ModelInstance instance = _friends[index];
            instance.World = SceneBuilder.Standing(instance.Model, pose.Position, FriendHeight, pose.Heading);
            string clip = pose.Speed switch
            {
                > 3.6f => "run",
                > 0.3f => "walk",
                _ when friend.State == FriendState.Home && (friend.SecondsAtHome < 6f || states.Current.Phase == GamePhase.Won) => "dance",
                _ when friend.State == FriendState.Lost && friend.Light > 0.05f => "gesture-positive",
                _ => "idle",
            };
            Animate(instance, clip, seconds, pose.Speed);
        }
    }

    private static void Animate(ModelInstance instance, string clip, float seconds, float speed)
    {
        AnimationPlayer player = instance.Animation;
        int index = -1;
        for (int candidate = 0; candidate < instance.Model.AnimationNames.Count; candidate++)
        {
            if (instance.Model.AnimationNames[candidate] == clip)
                index = candidate;
        }

        AnimationState playing = index < 0 ? null : player.FindState(index);
        if (index >= 0 && (playing is null || (playing.IsFading && playing.Weight < 0.5f && player.StateCount < 2)))
            playing = player.CrossFade(index, 0.18f);
        if (playing is not null)
            playing.Speed = clip switch { "walk" => MathF.Max(0.6f, speed / 2.4f), "run" => MathF.Max(0.7f, speed / 4.4f), _ => 1f };
        player.Update(seconds);
    }

    private void PlaceWood(GameSnapshot state, AnimalPose fox)
    {
        int needed = state.Wood.Count + state.WoodCarried;
        while (_wood.Count < needed)
            _wood.Add(_models.Wood.CreateInstance());
        for (int index = 0; index < _wood.Count; index++)
        {
            ModelInstance wood = _wood[index];
            wood.Visible = index < needed;
            if (index < state.Wood.Count)
                wood.World = SceneBuilder.Standing(_models.Wood, state.Wood[index], 0.34f, state.Wood[index].X * 3f);
            else if (index < needed)
                wood.World = CarriedWood(fox, index - state.Wood.Count);
        }
    }

    // The wood lies across the back of the fox, two pieces side by side and the third on them.
    private Matrix4x4 CarriedWood(AnimalPose fox, int piece)
    {
        float behind = piece switch { 0 => -0.02f, 1 => -0.24f, _ => -0.13f };
        Vector2 place = fox.Position + (Headings.Direction(fox.Heading) * behind);
        return SceneBuilder.Standing(_models.Wood, place, 0.24f, fox.Heading + (MathF.PI / 2f), piece == 2 ? 1.06f : 0.86f);
    }

    // The fox can always be seen: what stands near the camera disappears, and a tree or a rock close to the fox becomes
    // nearly transparent, so that the player still sees what the fox bumps into.
    private void FadeWhatHidesTheFox(AnimalPose fox, float seconds)
    {
        Vector2 eye = new(_camera.Position.X, _camera.Position.Z);
        Vector2 way = new Vector2(_camera.Target.X, _camera.Target.Z) - eye;
        float length = MathF.Max(way.Length(), 0.01f);
        Vector2 direction = way / length;
        float change = seconds > 0f ? MathF.Min(1f, seconds * 9f) : 1f;
        _obstacles.Sort((first, second) => DistanceToCamera(first).CompareTo(DistanceToCamera(second)));
        foreach (ModelInstance obstacle in _obstacles)
        {
            Vector2 offset = new Vector2(obstacle.World.M41, obstacle.World.M43) - eye;
            float along = Vector2.Dot(offset, direction);
            float beside = MathF.Abs((offset.X * direction.Y) - (offset.Y * direction.X));
            bool isInFront = along > -1.5f && along < length - 0.2f && beside < 2f;
            bool isNearCamera = offset.Length() < NearestToCamera || (isInFront && along < length - 2.2f);
            float wanted = isNearCamera ? 0f : isInFront && beside < 1.4f ? 0.16f : 1f;
            obstacle.Alpha = MathF.Abs(obstacle.Alpha - wanted) < 0.02f ? wanted : float.Lerp(obstacle.Alpha, wanted, change);
            obstacle.Visible = obstacle.Alpha > 0f;
        }
    }

    private float DistanceToCamera(ModelInstance instance) => Vector3.DistanceSquared(instance.World.Translation, _camera.Position);

    private void LightTheNight(GameSnapshot state, AnimalPose fox, Vector3 lantern, float seconds)
    {
        if (state.Fire > _fire + 0.05f && state.Phase == GamePhase.Playing && _time > 1f)
            _effects.ThrowSparks();

        // The fire grows and shrinks softly, whatever happens in the game.
        _fire = MathF.Abs(state.Fire - _fire) < 0.004f || state.Fire <= 0f ? state.Fire : float.Lerp(_fire, state.Fire, MathF.Min(1f, seconds * 3f));
        _beam = float.Lerp(_beam, state.IsRunning ? 0f : 1f, MathF.Min(1f, seconds * 3f));
        Vector3 beam = SceneBuilder.At(Headings.Direction(fox.Heading), -0.13f);
        _lighting.Update(_time, _fire, lantern, beam, _beam, SceneBuilder.At(fox.Position), _camera);
    }
}
