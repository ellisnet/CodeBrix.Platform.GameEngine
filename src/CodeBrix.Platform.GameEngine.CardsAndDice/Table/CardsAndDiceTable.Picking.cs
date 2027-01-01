using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Layout;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

public sealed partial class CardsAndDiceTable
{
    /// <summary>The last position of the pointer in table coordinates, or <see langword="null"/> before the first one and after <see cref="PointerLeave"/>.</summary>
    public Vector2? PointerPosition => _pointer;
    /// <summary>The topmost card under the pointer, if any.</summary>
    public Card? HoveredCard => _pointer is { } p ? CardAt(p) : null;
    /// <summary>The card that is pressed or dragged, if any. <see cref="IsDragging"/> tells the two apart.</summary>
    public Card? DraggedCard => _drag?.Card;
    /// <summary>Whether the pressed card has moved far enough to be dragged.</summary>
    public bool IsDragging => _drag != null && _dragMoved;
    /// <summary>The area the dragged card would be dropped into if it were released now, before asking its rules.</summary>
    public TableArea? DropTarget => _dropHighlight;

    /// <summary>
    /// The topmost card at a point in table coordinates, where the cards are drawn now, allowing for rotation and
    /// for the lift of a selected card. Cards of hidden and of shuffling areas are not found, nor the cards below the
    /// visible top of a Stack, nor a card that is on its way in a queued deal.
    /// </summary>
    public Card? CardAt(Vector2 point)
    {
        Check();
        if (_drag != null && IsShown(_drag) && Hit(_drag, point)) return _drag.Card;
        for (int i = _areas.Count - 1; i >= 0; i--)
        {
            if (!_areas[i].Visible || _areas[i].IsShuffling) continue;
            foreach (var card in DrawnCards(_areas[i]).Reverse())
                if (_visuals.TryGetValue(card.Id, out var v) && v != _drag && !ReferenceEquals(v, _flight?.Visual) && Hit(v, point)) return card;
        }
        return null;
    }
    /// <summary>The topmost die at a point in table coordinates (in its square), rolling or not.</summary>
    public TableDie? DieAt(Vector2 point)
    {
        Check();
        return _dice.LastOrDefault(d => Math.Abs(point.X - d.Center.X) <= d.Size / 2 && Math.Abs(point.Y - d.Center.Y) <= d.Size / 2);
    }
    /// <summary>The topmost visible area whose bounds contain a point in table coordinates.</summary>
    public TableArea? AreaAt(Vector2 point)
    {
        Check();
        return _areas.LastOrDefault(a => a.Visible && a.Bounds.Contains(point.X, point.Y));
    }
    /// <summary>The area that displays a pile, or <see langword="null"/>.</summary>
    public TableArea? AreaOf(CardPile pile)
    {
        Check(); ArgumentNullException.ThrowIfNull(pile);
        return _areas.FirstOrDefault(a => ReferenceEquals(a.Pile, pile));
    }
    /// <summary>Tells the table that the pointer has left it, for example after a touch: no card is hovered any more.</summary>
    public void PointerLeave() => _pointer = null;

    // The cards an area shows, in drawing order: a stack shows its top four, the top card last.
    private static IEnumerable<Card> DrawnCards(TableArea area) =>
        area.Layout == CardLayout.Stack ? area.Pile.Cards.Take(4).Reverse() : area.Pile.Cards;
}
