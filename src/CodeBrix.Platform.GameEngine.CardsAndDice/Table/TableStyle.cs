using System.Numerics;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

/// <summary>The colors and sizes of what a table draws around the artwork. A change shows in the next frame.</summary>
public sealed class TableStyle
{
    internal TableStyle() { }
    /// <summary>The fill of the box around an area.</summary>
    public GfxColor AreaFill { get; set; } = new(12, 25, 34, 70);
    /// <summary>The outline of the box around an area.</summary>
    public GfxColor AreaStroke { get; set; } = new(111, 142, 141, 90);
    /// <summary>The width of that outline.</summary>
    public float AreaStrokeWidth { get; set; } = 1;
    /// <summary>The corner radius of the box around an area.</summary>
    public float AreaCornerRadius { get; set; } = 12;
    /// <summary>The outline of the area a dragged card can be dropped into.</summary>
    public GfxColor DropHighlight { get; set; } = GfxColors.Gold;
    /// <summary>The outline of a selected, dragged or hovered card.</summary>
    public GfxColor CardHighlight { get; set; } = GfxColors.Gold;
    /// <summary>The width of that outline.</summary>
    public float CardHighlightWidth { get; set; } = 2;
    /// <summary>How much larger than the card the outline is.</summary>
    public float CardHighlightPadding { get; set; } = 6;
    /// <summary>The corner radius of the shadow and the outline of a card.</summary>
    public float CardCornerRadius { get; set; } = 8;
    /// <summary>The shadow of a card.</summary>
    public GfxColor CardShadow { get; set; } = new(0, 0, 0, 90);
    /// <summary>The shadow of a card during a shuffle.</summary>
    public GfxColor ShuffleShadow { get; set; } = new(0, 0, 0, 65);
    /// <summary>How far the shadow lies from the card.</summary>
    public Vector2 CardShadowOffset { get; set; } = new(5, 8);
    /// <summary>The shadow of a die.</summary>
    public GfxColor DieShadow { get; set; } = new(0, 0, 0, 80);
    /// <summary>The label on a die without face artwork.</summary>
    public GfxColor DieLabel { get; set; } = GfxColors.White;
    /// <summary>The ring around a held die and the text below it.</summary>
    public GfxColor Held { get; set; } = GfxColors.Gold;
    /// <summary>The width of that ring.</summary>
    public float HeldRingWidth { get; set; } = 3;
    /// <summary>The size of the text below a held die.</summary>
    public float HeldLabelSize { get; set; } = 13;
    /// <summary>The text below a held die, for example a translation. An empty text draws none.</summary>
    public string HeldLabel { get; set; } = "HELD";
}
