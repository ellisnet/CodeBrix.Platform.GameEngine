using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.CardsAndDice.Assets;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Dice;
using CodeBrix.GameEngine.CardsAndDice.Layout;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Direct.DrawLists;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Views;
using CodeBrix.GameEngine.Scenes;
using Microsoft.Extensions.Logging;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

/// <summary>
/// Animated cards and dice with optional engine wiring. Mutate on the engine thread, or before start.
/// Dispose after rendering has stopped so published frames no longer reference its images.
/// </summary>
public sealed partial class CardsAndDiceTable : IDisposable
{
    /// <summary>Duration of the embedded Vorbis shuffle clip, in seconds. Shuffles use real time to stay synchronized with audio.</summary>
    public const double ShuffleDurationSeconds = 3.063492;

    private const double FlipSeconds = .3;
    private const string SoundFolder = "sounds/";

    private sealed class Visual
    {
        public required Card Card;
        public Vector2 Position, Target;
        public float Width, Height, Angle, TargetAngle;
        public bool Face;
        public double FlipLeft;
        public bool IsSettled => FlipLeft <= 0 && Vector2.DistanceSquared(Position, Target) <= .25f && Math.Abs(Angle - TargetAngle) <= .1f;
    }
    private readonly List<TableArea> _areas = [];
    private readonly List<TableDie> _dice = [];
    private readonly Dictionary<Guid, Visual> _visuals = [];
    private readonly Dictionary<string, string> _custom = [];
    // internal (not private) so the test assembly can count cached images through the InternalsVisibleTo seam.
    internal readonly Dictionary<string, GfxImage> _images = [];
    private readonly HashSet<string> _sounds = [];
    private readonly string _soundPrefix = "cardsdice." + Guid.NewGuid().ToString("N") + ".";
    private readonly List<Visual> _drawOrder = [];
    private Engine? _engine;
    private DrawListDrawing? _drawing;
    private View? _view;
    private SceneLayer? _layer;
    private double _lastTime;
    private bool _disposed, _wasBusy;
    private Visual? _drag;
    private Vector2 _grab, _press;
    private Vector2? _pointer;
    private bool _dragMoved, _inputEnabled = true;
    private TableArea? _dropHighlight;
    private float _speed = 1;
    private readonly DrawList _list = new();
    /// <summary>Creates an unattached table; useful for headless rules and manual DrawList composition.</summary>
    public CardsAndDiceTable(int? seed = null) => Random = seed.HasValue ? new(seed.Value) : new();
    /// <summary>Random source for logical dice outcomes. Animation never consumes it.</summary>
    public Random Random { get; }
    /// <summary>Read-only table areas.</summary>
    public IReadOnlyList<TableArea> Areas => _areas.AsReadOnly();
    /// <summary>Read-only dice placements.</summary>
    public IReadOnlyList<TableDie> Dice => _dice.AsReadOnly();
    /// <summary>Removes animation travel and completes actions immediately when enabled.</summary>
    public bool ReducedMotion { get; set; }
    /// <summary>Positive animation speed multiplier.</summary>
    public float AnimationSpeed { get => _speed; set { if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value)); _speed = value; } }
    /// <summary>Opt-in sound effects, decoded from embedded streams on first use.</summary>
    public bool SoundEnabled { get; set; }
    /// <summary>Enables card dragging. Click and inspection events remain available.</summary>
    public bool DragEnabled { get; set; } = true;
    /// <summary>
    /// Disables pointer interaction, for example while the game displays a modal inspector. Turning it off cancels a
    /// drag at once.
    /// </summary>
    public bool InputEnabled { get => _inputEnabled; set { _inputEnabled = value; if (!value) CancelDrag(); } }
    /// <summary>
    /// The typeface of the labels on the dice, for example one loaded from a font file the game ships. The caller
    /// keeps ownership; dispose it after the table. <see langword="null"/> (the default) uses the default typeface
    /// of the computer.
    /// </summary>
    public GfxTypeface? LabelTypeface { get; set; }
    /// <summary>Colors and sizes of the boxes, shadows, outlines and labels the table draws.</summary>
    public TableStyle Style { get; } = new();
    /// <summary>Whether cards are moving/flipping, dice are rolling, or queued deals and steps remain.</summary>
    public bool IsAnimating => _flight != null || _steps.Count > 0 || IsStepWaiting || _areas.Any(a => a.IsShuffling) || AnyDieRolling() || _visuals.Values.Any(v => !v.IsSettled);
    /// <summary>Raised on a card click; the game chooses what selection means.</summary>
    public event Action<Card>? CardClicked;
    /// <summary>Raised on a die click; the default behavior toggles its hold flag first.</summary>
    public event Action<Die>? DieClicked;
    /// <summary>Raised on right click for inspection.</summary>
    public event Action<Card>? InspectRequested;
    /// <summary>Raised after a successful drop.</summary>
    public event Action<Card, TableArea>? CardDropped;
    /// <summary>Raised once when all current animations settle.</summary>
    public event Action? AnimationsCompleted;

    /// <summary>
    /// Registers custom SVG text under a unique key. No disk access is performed. The picture is drawn into
    /// the image cache before this method returns, so register many of them a few at a time.
    /// </summary>
    public void RegisterSvg(string key, string svg)
    {
        Check(); ArgumentException.ThrowIfNullOrWhiteSpace(key); ArgumentException.ThrowIfNullOrWhiteSpace(svg);
        if (_custom.ContainsKey(key) || AssetCatalog.All.Any(a => a.Key == key)) throw new ArgumentException("Artwork key already exists.", nameof(key));
        // Parse now so invalid custom art fails during setup rather than inside a frame.
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(svg)); using var resource = SvgResource.Load(stream);
        var image = Rasterize(resource, key);
        _custom.Add(key, svg); _images.Add(key, image);
    }
    /// <summary>Registers custom SVG from a caller-owned stream. The picture is drawn before this method returns.</summary>
    public void RegisterSvg(string key, Stream svg)
    {
        ArgumentNullException.ThrowIfNull(svg); using var reader = new StreamReader(svg, leaveOpen: true); RegisterSvg(key, reader.ReadToEnd());
    }
    /// <summary>Adds a pile, automatically handling its layout and card movement.</summary>
    public TableArea AddArea(CardPile pile, GfxRect bounds, CardLayout layout = CardLayout.Fan)
    {
        Check(); ArgumentNullException.ThrowIfNull(pile); ValidateRect(bounds);
        if (_areas.Any(a => ReferenceEquals(a.Pile, pile))) throw new ArgumentException("This pile already has an area.", nameof(pile));
        var area = new TableArea(pile, bounds, layout); _areas.Add(area); Synchronize(true); return area;
    }
    /// <summary>
    /// Takes an area off the table. Its pile keeps its cards and can be added again. Deal sequences that
    /// still have a card to deal from it or to it are canceled; other sequences go on.
    /// </summary>
    /// <param name="area">The area to remove.</param>
    /// <returns><see langword="true"/> if the area was on this table; otherwise, <see langword="false"/>.</returns>
    public bool RemoveArea(TableArea area)
    {
        Check(); ArgumentNullException.ThrowIfNull(area);
        if (!_areas.Contains(area)) return false;
        if (_drag != null && ReferenceEquals(_drag.Card.Pile, area.Pile)) CancelDrag();
        if (ReferenceEquals(_dropHighlight, area)) _dropHighlight = null;
        CancelDealsOf(area);
        _areas.Remove(area); Synchronize(false);
        // Nothing is drawn before the next frame, and a click until then must not find the removed cards.
        _drawOrder.RemoveAll(v => !_visuals.ContainsKey(v.Card.Id));
        return true;
    }
    /// <summary>Adds a die at a center position.</summary>
    public TableDie AddDie(Die die, Vector2 center, float size = 100)
    {
        Check(); ArgumentNullException.ThrowIfNull(die);
        if (!float.IsFinite(size) || size <= 0 || !float.IsFinite(center.X) || !float.IsFinite(center.Y)) throw new ArgumentOutOfRangeException(nameof(size));
        if (_dice.Any(d => ReferenceEquals(d.Die, die))) throw new ArgumentException("Die already placed.", nameof(die));
        var item = new TableDie(die, center, size); _dice.Add(item); return item;
    }
    /// <summary>Takes a die off the table. The die itself remains usable.</summary>
    /// <param name="die">The die to remove.</param>
    /// <returns><see langword="true"/> if the die was on this table; otherwise, <see langword="false"/>.</returns>
    public bool RemoveDie(TableDie die)
    {
        Check(); ArgumentNullException.ThrowIfNull(die); return _dice.Remove(die);
    }
    /// <summary>Clears placement and interaction state and cancels queued deals and steps. Logical piles and dice remain usable.</summary>
    public void Clear()
    {
        Check(); CancelPreparation(); CancelSteps(); CancelDrag(); _areas.Clear(); _dice.Clear(); _visuals.Clear(); _drawOrder.Clear(); _wasBusy = false;
    }
    /// <summary>
    /// Prepares both sides of cards in the table-owned image cache. Call during setup/loading,
    /// on the engine thread, before animations start. Repeated keys reuse the cached image.
    /// </summary>
    public void PrepareCards(IEnumerable<Card> cards)
    {
        Check(); ArgumentNullException.ThrowIfNull(cards);
        foreach (var card in cards)
        {
            ArgumentNullException.ThrowIfNull(card);
            Image(card.Definition.Back); Image(card.Definition.Face);
        }
    }
    /// <summary>Shuffles a pile logically, then animates a riffle.</summary>
    public void Shuffle(CardPile pile, Random? random = null)
    {
        Check(); ArgumentNullException.ThrowIfNull(pile);
        var area = _areas.FirstOrDefault(a => ReferenceEquals(a.Pile, pile));
        if (area?.ShuffleLeft > 0) return;
        PrepareCards(pile.Cards);
        pile.Shuffle(random ?? Random); StartRiffle(area);
    }
    /// <summary>
    /// Shows a shuffle the game decided itself: puts the pile in the given order, then animates a riffle. No random
    /// number is drawn. Unlike <see cref="Shuffle"/>, the order also applies while the pile is still being shuffled;
    /// the running riffle then goes on to its end.
    /// </summary>
    /// <param name="pile">The pile.</param>
    /// <param name="order">Entry k is the index, in the present order, of the card that goes to position k (0 is the top).</param>
    /// <exception cref="ArgumentException">The order does not name every card of the pile exactly once.</exception>
    public void ShuffleToOrder(CardPile pile, IReadOnlyList<int> order)
    {
        Check(); ArgumentNullException.ThrowIfNull(pile);
        PrepareCards(pile.Cards); pile.ApplyOrder(order); StartRiffle(AreaOf(pile));
    }
    private void StartRiffle(TableArea? area)
    {
        if (area == null || area.Pile.Count < 2) return;
        bool alreadyShuffling = _areas.Any(a => a.IsShuffling);
        CancelDrag();
        if (ReducedMotion) area.ShuffleLeft = 0;
        else if (!area.IsShuffling) area.ShuffleLeft = ShuffleDurationSeconds;
        _wasBusy |= !ReducedMotion;
        if (!ReducedMotion && !alreadyShuffling) Play("card-shuffle.ogg");
    }
    /// <summary>Deals cards and animates their movement from the draw pile to the target hand.</summary>
    public IReadOnlyList<Card> Deal(Deck deck, CardPile hand, int count = 1, bool faceUp = true)
    {
        Check(); ArgumentNullException.ThrowIfNull(deck); ArgumentNullException.ThrowIfNull(hand);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        PrepareCards(deck.DrawPile.Cards.Take(count));
        Synchronize(false); var dealt = deck.Deal(count, hand, false); Synchronize(false);
        foreach (var card in dealt) if (faceUp) Flip(card, true);
        if (dealt.Count > 0) Play("card-slide-1.ogg"); _wasBusy |= IsAnimating; return dealt;
    }
    /// <summary>Changes facing with a centered horizontal flip, independent of rotation.</summary>
    public void Flip(Card card, bool? faceUp = null)
    {
        Check(); ArgumentNullException.ThrowIfNull(card); bool target = faceUp ?? !card.IsFaceUp;
        if (target == card.IsFaceUp) return;
        Image(target ? card.Definition.Face : card.Definition.Back);
        card.IsFaceUp = target;
        if (_visuals.TryGetValue(card.Id, out var v)) { v.FlipLeft = ReducedMotion ? 0 : FlipSeconds; if (ReducedMotion) v.Face = target; }
        _wasBusy |= IsAnimating; Play("card-place-1.ogg");
    }
    /// <summary>Rotates a card without changing its face.</summary>
    public void Rotate(Card card, float degrees = 180)
    {
        Check(); ArgumentNullException.ThrowIfNull(card); if (!float.IsFinite(degrees)) throw new ArgumentOutOfRangeException(nameof(degrees));
        card.Rotation = (card.Rotation + degrees) % 360;
    }
    /// <summary>Attempts a drop, applying all acceptance rules before moving any cards.</summary>
    public bool TryDrop(Card card, TableArea target)
    {
        Check(); ArgumentNullException.ThrowIfNull(card); ArgumentNullException.ThrowIfNull(target);
        if (!_areas.Contains(target) || !target.AcceptsDrops || target.CanDrop?.Invoke(card) == false) return false;
        if (ReferenceEquals(card.Pile, target.Pile)) return true;
        var occupant = target.SingleCard ? target.Pile.Peek() : null;
        if (occupant != null)
        {
            switch (target.OccupiedRule)
            {
                case OccupiedDropRule.Reject: return false;
                case OccupiedDropRule.Swap:
                    if (card.Pile is null) return false;
                    var source = _areas.FirstOrDefault(a => ReferenceEquals(a.Pile, card.Pile));
                    if (source != null && (!source.AcceptsDrops || source.CanDrop?.Invoke(occupant) == false)) return false;
                    card.Pile.Add(occupant);
                    break;
                case OccupiedDropRule.Displace:
                    if (target.DisplacementPile is null || ReferenceEquals(target.DisplacementPile, target.Pile)) return false;
                    target.DisplacementPile.Add(occupant); break;
                case OccupiedDropRule.Stack: break;
                default: throw new ArgumentOutOfRangeException(nameof(target));
            }
        }
        target.Pile.Add(card, onTop: target.Layout == CardLayout.Stack); CardDropped?.Invoke(card, target); Play("card-place-1.ogg"); return true;
    }
    /// <summary>Advances presentation in seconds. An attached table calls this automatically using pause-safe engine time.</summary>
    public void Update(double seconds)
    {
        Check(); if (!double.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        foreach (var preparation in _preparations) preparation.Pump(_images);
        _preparations.RemoveAll(p => p.IsComplete);
        Synchronize(false); double dt = seconds * AnimationSpeed;
        // A flight whose card the game has moved ends now, also while a shuffle holds the queue.
        if (IsFlightStale) CancelDeals();
        double shuffleWait = _areas.Count == 0 ? 0 : _areas.Max(a => a.ShuffleLeft);
        foreach (var a in _areas) a.ShuffleLeft = ReducedMotion ? 0 : Math.Max(0, a.ShuffleLeft - seconds);
        foreach (var d in _dice) { bool rolling = d.RollLeft > 0; d.RollLeft = ReducedMotion ? 0 : Math.Max(0, d.RollLeft - dt); if (rolling && d.RollLeft == 0) Play("die-throw-1.ogg"); }
        if (!IsRiffling)
            AdvanceSteps(Math.Max(0, seconds - shuffleWait) * AnimationSpeed);
        foreach (var v in _visuals.Values)
        {
            if (ReferenceEquals(v, _flight?.Visual)) continue;
            if (v != _drag) { v.Position = ReducedMotion ? v.Target : Vector2.Lerp(v.Position, v.Target, (float)(1 - Math.Exp(-dt * 14))); if (Vector2.DistanceSquared(v.Position, v.Target) < .25f) v.Position = v.Target; }
            v.Angle = ReducedMotion ? v.TargetAngle : v.Angle + (v.TargetAngle - v.Angle) * (float)(1 - Math.Exp(-dt * 14));
            v.FlipLeft = ReducedMotion ? 0 : Math.Max(0, v.FlipLeft - dt);
            if (v.FlipLeft <= .15) v.Face = v.Card.IsFaceUp;
        }
        bool busy = IsAnimating;
        if (_wasBusy && !busy) { _wasBusy = false; AnimationsCompleted?.Invoke(); } else _wasBusy = busy;
    }
    /// <summary>
    /// Completes all current visual motion and the queued deals and steps without changing logical outcomes. Steps
    /// that an event handler queues meanwhile (other than deals) are left for the next Update.
    /// </summary>
    public void CompleteAnimations()
    {
        Check(); bool reduced = ReducedMotion; ReducedMotion = true; Update(0); ReducedMotion = reduced;
    }
    private void Synchronize(bool snap)
    {
        var present = new HashSet<Guid>();
        foreach (var area in _areas)
        {
            ValidateRect(area.Bounds);
            var poses = CardLayouts.Arrange(area.Layout, area.Pile.Count, area.Bounds.Left, area.Bounds.Top, area.Bounds.Width, area.Bounds.Height, area.CardWidth, area.CardHeight);
            for (int i = 0; i < area.Pile.Count; i++)
            {
                var card = area.Pile.Cards[i]; present.Add(card.Id);
                var pose = area.Layout == CardLayout.Manual && area.ManualPoses.TryGetValue(card.Id, out var manual) ? manual : poses[i];
                if (!_visuals.TryGetValue(card.Id, out var v)) _visuals.Add(card.Id, v = new() { Card = card, Position = pose.Center, Face = card.IsFaceUp, Angle = pose.Rotation + card.Rotation });
                v.Target = pose.Center; v.Width = area.CardWidth; v.Height = area.CardHeight; v.TargetAngle = pose.Rotation + card.Rotation;
                if (snap) v.Position = v.Target;
            }
        }
        foreach (var id in _visuals.Keys.Where(id => !present.Contains(id)).ToArray()) _visuals.Remove(id);
    }
    /// <summary>Appends current tabletop visuals to a caller-owned draw list.</summary>
    public void Draw(DrawList list)
    {
        Check(); ArgumentNullException.ThrowIfNull(list); Synchronize(false); _drawOrder.Clear();
        var hovered = HoveredCard;
        foreach (var a in _areas)
        {
            if (!a.Visible) continue;
            bool highlighted = ReferenceEquals(a, _dropHighlight);
            if (a.ShowFrame || highlighted) list.Rectangle(a.Bounds, Style.AreaFill, highlighted ? Style.DropHighlight : Style.AreaStroke, Style.AreaStrokeWidth, Style.AreaCornerRadius);
            if (a.ShuffleLeft > 0) { DrawShuffle(list, a); continue; }
            foreach (var card in DrawnCards(a)) if (_visuals.TryGetValue(card.Id, out var v) && v != _drag && !ReferenceEquals(v, _flight?.Visual))
            {
                DrawCard(list, v, 0, hovered); _drawOrder.Add(v);
            }
        }
        foreach (var d in _dice) DrawDie(list, d);
        if (_flight != null) DrawCard(list, _flight.Visual, 0, hovered);
        if (_drag != null && IsShown(_drag)) { DrawCard(list, _drag, 0, hovered); _drawOrder.Add(_drag); }
    }
    private static float Ease(double value)
    {
        float t = (float)Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
    private void DrawShuffle(DrawList list, TableArea area)
    {
        // Show representative cards as two packets, then riffle them together one by one.
        // These are presentation poses only: logical card ownership and RNG stay untouched.
        double progress = 1 - area.ShuffleLeft / ShuffleDurationSeconds;
        float lift = Ease(progress / .12) * (1 - Ease((progress - .86) / .14));
        float split = Ease((progress - .12) / .20);
        float square = Ease((progress - .76) / .10);
        int count = Math.Min(16, area.Pile.Count);
        for (int layer = count - 1; layer >= 0; layer--)
        {
            // The right packet's top card is fed last and drawn over the left top card.
            // Swapping these two layers while packets are separated avoids a visible z-order pop.
            int i = count >= 2 && progress > .70 && layer < 2 ? 1 - layer : layer;
            // The card that finishes on top must also be the logical top card,
            // including decks with different backs or face-up shuffling.
            int cardIndex = count >= 2 && i < 2 ? 1 - i : i;
            var card = area.Pile.Cards[cardIndex];
            float side = i % 2 == 0 ? -1 : 1;
            int feedOrder = i == 0 ? count - 2 : i == 1 ? count - 1 : count - 1 - i;
            float feed = Ease(((progress - .34) / .42 * count - feedOrder) / 1.4);
            float spread = side * area.CardWidth * .62f * split * (1 - feed);
            float depth = Math.Min(i, 7) * 2f;
            float x = area.Bounds.MidX + area.CardWidth * .65f * lift + spread + depth * .30f * (1 - square);
            float y = area.Bounds.MidY - 22 * lift - depth * (1 - square)
                - 16 * MathF.Sin(feed * MathF.PI) * split;
            float angle = side * 13 * split * (1 - feed);
            list.Rectangle(x + Style.CardShadowOffset.X, y + Style.CardShadowOffset.Y, area.CardWidth, area.CardHeight, Style.ShuffleShadow, cornerRadius: Style.CardCornerRadius, rotation: angle);
            list.Image(Image(card.IsFaceUp ? card.Definition.Face : card.Definition.Back), x, y,
                area.CardWidth, area.CardHeight, angle, fit: DrawImageFit.Stretch);
        }
    }
    private void DrawCard(DrawList list, Visual v, float shuffle, Card? hovered)
    {
        float x = v.Position.X + shuffle, y = v.Position.Y - Lift(v);
        float sx = v.FlipLeft > 0 ? Math.Max(.015f, Math.Abs((float)Math.Cos((1 - v.FlipLeft / FlipSeconds) * Math.PI))) : 1;
        float width = v.Width * sx;
        list.Rectangle(x + Style.CardShadowOffset.X, y + Style.CardShadowOffset.Y, width, v.Height, Style.CardShadow, cornerRadius: Style.CardCornerRadius, rotation: v.Angle);
        if (v.Card.IsSelected || v == _drag || ReferenceEquals(v.Card, hovered))
            list.Rectangle(x, y, width + Style.CardHighlightPadding, v.Height + Style.CardHighlightPadding, GfxColors.Transparent, Style.CardHighlight, Style.CardHighlightWidth, Style.CardCornerRadius, rotation: v.Angle);
        list.Image(Image(v.Face ? v.Card.Definition.Face : v.Card.Definition.Back), x, y, width, v.Height, v.Angle, fit: DrawImageFit.Stretch);
    }
    private void DrawDie(DrawList list, TableDie d)
    {
        double t = d.RollLeft; float x = d.Center.X + (float)(Math.Sin(t * 35) * 25 * t), y = d.Center.Y - (float)(Math.Abs(Math.Sin(t * 19)) * 50 * t);
        int index = t > 0 ? (int)(t * 23) % d.Die.Faces.Count : d.Die.ResultIndex ?? 0;
        var face = d.Die.Faces[index]; string shape = $"dice/d{d.Die.Faces.Count}.svg";
        if (!AssetCatalog.All.Any(a => a.Key == shape)) shape = "dice/numbered.svg";
        float angle = (float)(t * 700);
        list.Circle(x + 4, d.Center.Y + d.Size * .35, d.Size * .38, Style.DieShadow);
        if (d.Die.IsHeld) list.Circle(x, y, d.Size * .60, new GfxColor(0, 0, 0, 0), Style.Held, Style.HeldRingWidth);
        if (d.Die.HasPips && face.Artwork is { } whole)
        {
            float tumble = t > 0 ? 1 - .18f * MathF.Abs(MathF.Sin((float)t * 19)) : 1;
            list.Image(Image(whole), x, y, d.Size * tumble, d.Size, angle, fit: DrawImageFit.Stretch);
        }
        else
        {
            list.Image(Image(shape), x, y, d.Size, d.Size, angle);
            if (face.Artwork is { } artwork) list.Image(Image(artwork), x, y, d.Size * .44, d.Size * .44, angle);
            else list.Text(d.Die.Result == null && t == 0 ? "?" : face.Label, x, y, LabelTypeface ?? GfxTypeface.Default, d.Size * .29, Style.DieLabel, rotation: angle);
        }
        if (d.Die.IsHeld && !string.IsNullOrEmpty(Style.HeldLabel)) list.Text(Style.HeldLabel, d.Center.X, d.Center.Y + d.Size * .78, LabelTypeface ?? GfxTypeface.Default, Style.HeldLabelSize, Style.Held);
    }
    /// <summary>Gets a cached raster image of bundled or registered SVG. Table-owned; never dispose it yourself.</summary>
    public GfxImage Image(string key)
    {
        Check(); if (_images.TryGetValue(key, out var image)) return image;
        using var stream = _custom.TryGetValue(key, out var svg) ? new MemoryStream(Encoding.UTF8.GetBytes(svg)) : AssetCatalog.Open(key);
        using var resource = SvgResource.Load(stream);
        image = Rasterize(resource, key); _images.Add(key, image); return image;
    }
    internal static GfxImage Rasterize(SvgResource resource, string key)
    {
        float ratio = resource.IntrinsicSize.Height / resource.IntrinsicSize.Width;
        int width = key.StartsWith("symbols/") ? 144 : 480;
        using var bitmap = resource.Rasterize(width, Math.Clamp((int)(width * ratio), 1, 840)).Copy();
        return GfxImage.FromBitmap(bitmap);
    }
    /// <summary>Handles pointer input in table coordinates. Returns whether the table consumed the event.</summary>
    public bool Pointer(Vector2 point, bool pressed = false, bool released = false, bool inspect = false)
    {
        Check(); if (!InputEnabled) { CancelDrag(); return false; }
        _pointer = point;
        if (_drag != null && !IsShown(_drag)) CancelDrag();
        if (_drag != null)
        {
            if (DragEnabled && CanDrag?.Invoke(_drag.Card) != false && Vector2.Distance(point, _press) > 4) _dragMoved = true;
            if (_dragMoved) { _drag.Position = point - _grab; _dropHighlight = _areas.LastOrDefault(a => a.Visible && a.AcceptsDrops && a.Bounds.Contains(point.X, point.Y)); }
            if (released)
            {
                var v = _drag; bool moved = _dragMoved; var target = _dropHighlight; CancelDrag();
                if (moved)
                {
                    if (target != null && TryDrop(v.Card, target) && target.Layout == CardLayout.Manual)
                        target.ManualPoses[v.Card.Id] = new(v.Position + new Vector2(0, v.Card.IsSelected ? 14 : 0), v.Angle - v.Card.Rotation);
                }
                else { SelectOnClick(v.Card); CardClicked?.Invoke(v.Card); }
            }
            return true;
        }
        var hit = _drawOrder.LastOrDefault(v => !ReferenceEquals(v, _flight?.Visual) && IsShown(v) && Hit(v, point));
        if (inspect && hit != null) { InspectRequested?.Invoke(hit.Card); return true; }
        if (!pressed) return false;
        if (hit != null)
        {
            _drag = hit; _press = point;
            hit.Position -= new Vector2(0, hit.Card.IsSelected ? 14 : 0);
            _grab = point - hit.Position; _dragMoved = false; return true;
        }
        var die = DieAt(point);
        if (die != null && die.RollLeft == 0) { die.Die.IsHeld = !die.Die.IsHeld; DieClicked?.Invoke(die.Die); return true; }
        return false;
    }
    private bool IsShown(Visual v) => _areas.Any(a => a.Visible && ReferenceEquals(a.Pile, v.Card.Pile));
    private float Lift(Visual v) => v != _drag && v.Card.IsSelected ? 14 : 0;
    private bool Hit(Visual v, Vector2 p)
    {
        var d = p - (v.Position - new Vector2(0, Lift(v))); double a = -v.Angle * Math.PI / 180;
        double x = d.X * Math.Cos(a) - d.Y * Math.Sin(a), y = d.X * Math.Sin(a) + d.Y * Math.Cos(a);
        return Math.Abs(x) <= v.Width / 2 && Math.Abs(y) <= v.Height / 2;
    }
    /// <summary>Cancels a drag, leaving ownership unchanged and returning the visual to its layout.</summary>
    public void CancelDrag() { _drag = null; _dragMoved = false; _dropHighlight = null; }
    internal void Attach(Engine engine, RenderSurfaceHostBase host, View view, Rectangle bounds)
    {
        Check(); _engine = engine; _view = view; _drawing = new(host, view, bounds, _list, "CardsAndDice"); Wire();
    }
    internal void Attach(Engine engine, RenderSurfaceHostBase host, View view, SceneLayer layer, Rectangle bounds)
    {
        Check(); _engine = engine; _view = view; _layer = layer; _drawing = new(host, layer, bounds, _list, "CardsAndDice"); Wire();
    }
    private void Wire()
    {
        _lastTime = _engine!.TotalSecondsEngineRunning; _engine.BeforeFrameRender += Frame; _engine.Paused += CancelDrag; _engine.Disposing += Dispose;
        _engine.Input.MouseEventPoller!.MouseEvent += Mouse; _engine.Input.MouseEventPoller!.StartMonitoringMouse();
    }
    private void Mouse(MouseEventArgs e)
    {
        var p = e.CurrentPosition;
        Vector2 point = new(p.X, p.Y);
        if (_layer != null) { var world = _view!.ScreenPxToWorldPx(_layer, p); point = new(world.X, world.Y); }
        Pointer(point, e.LeftButtonJustPressed, e.LeftButtonJustReleased, e.RightButtonJustPressed);
    }
    private void Frame()
    {
        double now = _engine!.TotalSecondsEngineRunning; Update(Math.Max(0, now - _lastTime)); _lastTime = now;
        _list.Clear(); Draw(_list); _list.Publish();
    }
    /// <summary>
    /// Plays one of the bundled sounds, for example for a button of the game. Nothing is played while
    /// <see cref="SoundEnabled"/> is off.
    /// </summary>
    /// <param name="key">The key of the sound in <see cref="AssetCatalog"/>, such as "sounds/card-slide-1.ogg".</param>
    /// <param name="volume">The volume, from 0 to 1. The table plays its own sounds at one half.</param>
    /// <exception cref="ArgumentException">The catalog has no sound with this key.</exception>
    public void PlaySound(string key, float volume = .5f)
    {
        Check(); ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!float.IsFinite(volume) || volume < 0 || volume > 1) throw new ArgumentOutOfRangeException(nameof(volume));
        if (!key.StartsWith(SoundFolder, StringComparison.Ordinal) || !AssetCatalog.All.Any(a => a.Key == key))
            throw new ArgumentException($"No CardsAndDice sound named '{key}'.", nameof(key));
        Play(key[SoundFolder.Length..], volume);
    }
    private void Play(string name, float volume = .5f)
    {
        if (!SoundEnabled) return;
        string key = _soundPrefix + name;
        try
        {
            if (_sounds.Add(key)) { using var stream = AssetCatalog.Open(SoundFolder + name); AudioResourceManager.Instance.LoadFromStream(key, stream, ".ogg"); }
            AudioResourceManager.Instance.TryPlaySfx(key, volume);
        }
        catch (Exception ex) { SoundEnabled = false; Engine.Logger.LogWarning(ex, "CardsAndDice sound disabled after audio failure."); }
    }
    internal static void ValidateRect(GfxRect r)
    {
        if (!float.IsFinite(r.Left) || !float.IsFinite(r.Top) || !float.IsFinite(r.Right) || !float.IsFinite(r.Bottom) || r.Width <= 0 || r.Height <= 0) throw new ArgumentOutOfRangeException(nameof(r));
    }
    private void Check() => ObjectDisposedException.ThrowIf(_disposed, this);
    /// <summary>Detaches input and frame hooks, then releases owned drawing, image, and audio resources.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_engine != null) { _engine.BeforeFrameRender -= Frame; _engine.Paused -= CancelDrag; _engine.Disposing -= Dispose; _engine.Input.MouseEventPoller!.MouseEvent -= Mouse; }
        CancelPreparation(); CancelSteps(); CancelDrag(); _drawing?.Dispose(); _list.Clear(); _list.Publish();
        foreach (var image in _images.Values) image.Dispose(); _images.Clear();
        foreach (var sound in _sounds) AudioResourceManager.Instance.Unload(sound);
        _sounds.Clear(); _disposed = true;
    }
}
