using System;
using System.Collections.Generic;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Layout;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

/// <summary>A named region displaying a pile. Coordinates are in the table's drawing space.</summary>
public sealed class TableArea
{
    private GfxRect _bounds;
    private CardLayout _layout;
    private float _cardWidth = 110, _cardHeight = 168;
    internal TableArea(CardPile pile, GfxRect bounds, CardLayout layout) { Pile = pile; Bounds = bounds; Layout = layout; }
    /// <summary>Cards displayed in this area.</summary>
    public CardPile Pile { get; }
    /// <summary>Layout and drop-target rectangle. It must be finite, with a positive width and height.</summary>
    public GfxRect Bounds { get => _bounds; set { CardsAndDiceTable.ValidateRect(value); _bounds = value; } }
    /// <summary>Layout style.</summary>
    public CardLayout Layout { get => _layout; set { if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value)); _layout = value; } }
    /// <summary>Displayed card width; finite and positive.</summary>
    public float CardWidth { get => _cardWidth; set => _cardWidth = CheckSize(value); }
    /// <summary>Displayed card height; finite and positive.</summary>
    public float CardHeight { get => _cardHeight; set => _cardHeight = CheckSize(value); }
    /// <summary>
    /// Whether the area and its cards are on the table. A hidden area is not drawn and takes no clicks or
    /// drags, but its pile stays in play: cards can be dealt from it and to it.
    /// </summary>
    public bool Visible { get; set; } = true;
    /// <summary>
    /// Whether the faint box around the area is drawn. Without it the cards are still drawn, and the box
    /// still appears, highlighted, while a dragged card can be dropped here.
    /// </summary>
    public bool ShowFrame { get; set; } = true;
    /// <summary>Whether dragged cards may be dropped here.</summary>
    public bool AcceptsDrops { get; set; } = true;
    /// <summary>Optional game rule, evaluated before any ownership changes.</summary>
    public Func<Card, bool>? CanDrop { get; set; }
    /// <summary>Whether this is a single-card slot.</summary>
    public bool SingleCard { get; set; }
    /// <summary>Rule used for an occupied single-card slot.</summary>
    public OccupiedDropRule OccupiedRule { get; set; } = OccupiedDropRule.Reject;
    /// <summary>Destination for a displaced occupant.</summary>
    public CardPile? DisplacementPile { get; set; }
    /// <summary>Explicit poses used by Manual layout.</summary>
    public Dictionary<Guid, CardPose> ManualPoses { get; } = [];
    /// <summary>
    /// Whether the shuffle of this pile is being shown. Its cards cannot be clicked meanwhile, and queued deals and
    /// steps wait.
    /// </summary>
    public bool IsShuffling => ShuffleLeft > 0;
    /// <summary>Real seconds left of the shuffle being shown; zero when there is none.</summary>
    public double ShuffleSecondsLeft => ShuffleLeft;
    internal double ShuffleLeft;
    internal static float CheckSize(float value) => float.IsFinite(value) && value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
}
