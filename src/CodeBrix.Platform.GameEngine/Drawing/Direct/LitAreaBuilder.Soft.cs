using System;
using System.Buffers;
using System.Drawing;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //CodeBrix (not from Gondwana)

/// <content>
/// The soft edges of the shadows of a light that is not a point but a small disc.
/// </content>
/// <remarks>
/// <para>
/// The outline is then the one of everything that at least a part of the disc reaches: what the outermost points of
/// the disc see behind each edge is added to the outline of its center. How much of the disc is seen from a place is
/// computed for a grid of places and kept as a small image. The outline still cuts the light off at the walls, so the
/// image never has to be sharp there, and nothing of it can come out behind a wall.
/// </para>
/// <para>
/// From one place, every face in between hides a piece of the disc. The pieces are joined, so a small pillar in
/// front of a large light hides less and less with the distance, and two pillars behind each other are not counted
/// twice. No samples are taken of the disc, so there are no steps in the shadow.
/// </para>
/// <para>
/// Most places see all of the disc or nothing. Only an end of a row of faces can change that, so the grid is
/// computed in blocks, place by place only where the shadow of such an end falls.
/// </para>
/// </remarks>
internal sealed partial class LitAreaBuilder
{
    // Edges that begin more shadows than this do so without a fan: a light in a very fine grating.
    private const int LargestFanCount = 200;

    // The grid is computed in blocks of this many places in each direction.
    private const int BlockSize = 8;

    private const int LargestMask = 288;

    // How much of a disc lies below a line through it, from -1 to 1.
    private static readonly float[] DiscShare = MakeDiscShare();

    private struct SoftFace
    {
        public bool IsVertical;
        public int NormalSign;              // from the open side into the blocker
        public double Plane, From, To, Depth;
        public double SeenFrom, SeenTo;     // the outlines touch it here
    }

    private struct Edge
    {
        public double X, Y, Distance;
        public double Reach;                // how far from the light its shadow is still of interest
        public int LitSides;                // where the light passes: 1 at larger angles, 2 at smaller ones, 3 on both sides
        public int FanSides;                // those of them that have been added to the outline
    }

    private struct FacePiece
    {
        public double StartX, StartY, EndX, EndY;
    }

    private SoftFace[] _softFaces = new SoftFace[64];
    private int _softFaceCount;
    private SoftFace[] _fanFaces = new SoftFace[32];
    private int _fanFaceCount;
    private double[] _fanAngles = new double[32];
    private Edge[] _edges = new Edge[64];
    private int _edgeCount;
    private FacePiece[] _pieces = new FacePiece[64];
    private int _pieceCount;
    private byte[] _mask = [];
    private int _maskColumns, _maskRows;
    private double _maskLeft, _maskTop, _maskCell;
    private int[] _columnCells = [], _rowCells = [];
    private bool _areTilesSmall;
    private bool[] _wallBlocks = [];
    private int _wallBlockColumns;

    private readonly double[] _hiddenFrom = new double[16], _hiddenTo = new double[16];

    private double _discRadius;
    private double _narrowest;              // half the width of the softest edge the grid can show without steps

    /// <summary>
    /// Makes the outline of what a light of some size reaches, and an image of how much of the light arrives.
    /// </summary>
    /// <param name="blockers">The blockers.</param>
    /// <param name="center">The center of the light in world pixels.</param>
    /// <param name="radius">How far the light reaches.</param>
    /// <param name="sourceSize">The radius of the light itself.</param>
    /// <returns>The area, or null when no blocker is near the light.</returns>
    internal SoftLitArea? BuildSoft(DirectLightBlockers blockers, PointF center, float radius, float sourceSize)
    {
        if (!Collect(blockers, center, radius))
            return null;

        FindOrigins();
        PrepareMask(blockers.SceneLayer.OriginPx);

        foreach (var (left, top, right, bottom) in _litBlocks)
            FillMask(left, top, right, bottom);

        for (int i = _origins.Count - 1; i >= 0; i--)
        {
            var (x, y) = _origins[i];
            double size = MakeRoom(ref x, ref y, Math.Min(sourceSize, radius * 0.5));
            _originX = x;
            _originY = y;
            _discRadius = size;
            _edgeCount = 0;
            CollectSoftFaces();
            AddOutlineFrom(x, y);
            FindEdges();

            // A fan can find edges that the center does not see, and see a known one from its other side.
            for (int count = 0, before = -1; count != before && count < LargestFanCount;)
            {
                before = count;

                for (int edge = 0; edge < _edgeCount && count < LargestFanCount; edge++)
                {
                    int sides = _edges[edge].LitSides & ~_edges[edge].FanSides;
                    _edges[edge].FanSides |= sides;

                    for (int side = 1; side <= 2; side++)
                    {
                        if ((sides & side) == 0)
                            continue;

                        count++;

                        int sign = side == 1 ? 1 : -1;
                        double outermost = FindOutermost(_edges[edge], sign);

                        // Behind two edges there may be a gap that only the points in between see through.
                        if (AddFan(_edges[edge], sign, outermost))
                        {
                            for (int part = 1; part < 4; part++)
                                AddFan(_edges[edge], sign, outermost - part * 0.25);
                        }
                    }
                }
            }

            AddToMask();
        }

        var mask = _mask;
        _mask = [];
        return new SoftLitArea(
            _path.Detach(),
            mask,
            _maskColumns,
            _maskRows,
            (float)(_maskLeft - _centerX),
            (float)(_maskTop - _centerY),
            (float)_maskCell,
            FindFirstBlock());
    }

    // ---- The disc ----

    // The disc must not stand in a wall. It is moved away from walls it touches, and is smaller where there is no room.
    private double MakeRoom(ref double x, ref double y, double size)
    {
        double startRoom = NearestBlock(x, y, size, out _, out _);

        for (double wanted = size; wanted > startRoom; wanted *= 0.75)
        {
            double newX = x, newY = y;

            for (int step = 0; step < 4; step++)
            {
                double room = NearestBlock(newX, newY, wanted, out double nearX, out double nearY);

                // Never to the other side of a wall.
                if (room >= wanted - Near && IsLineClear(x, y, newX, newY))
                {
                    x = newX;
                    y = newY;
                    return Math.Min(room, wanted);
                }

                if (!(room > 0))
                    break;

                newX = nearX + (newX - nearX) * wanted / room;
                newY = nearY + (newY - nearY) * wanted / room;
            }
        }

        return Math.Min(size, startRoom);
    }

    private bool IsLineClear(double fromX, double fromY, double toX, double toY)
    {
        if (_cellColumns > 0)
        {
            int firstColumn = (int)Math.Floor((Math.Min(fromX, toX) - _cellsLeft) / _cellWidth);
            int lastColumn = (int)Math.Floor((Math.Max(fromX, toX) - _cellsLeft) / _cellWidth);
            int firstRow = (int)Math.Floor((Math.Min(fromY, toY) - _cellsTop) / _cellHeight);
            int lastRow = (int)Math.Floor((Math.Max(fromY, toY) - _cellsTop) / _cellHeight);

            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    if (IsCellBlocked(column, row) && Crosses(CellBlock(column, row)))
                        return false;
                }
            }
        }

        for (int i = 0; i < _blockCount; i++)
        {
            if (Crosses(_blocks[i]))
                return false;
        }

        return true;

        bool Crosses(in Block block)
        {
            double enter = 0, leave = 1;
            return Clip(fromX, toX - fromX, block.Left, block.Right, ref enter, ref leave) &&
                Clip(fromY, toY - fromY, block.Top, block.Bottom, ref enter, ref leave) && enter < leave;
        }

        static bool Clip(double from, double delta, double low, double high, ref double enter, ref double leave)
        {
            if (delta == 0)
                return from > low && from < high;

            double first = (low - from) / delta, second = (high - from) / delta;
            enter = Math.Max(enter, Math.Min(first, second));
            leave = Math.Min(leave, Math.Max(first, second));
            return true;
        }
    }

    private double NearestBlock(double x, double y, double size, out double nearX, out double nearY)
    {
        double nearest = double.PositiveInfinity;
        double bestX = x, bestY = y;

        void Try(in Block block)
        {
            double blockX = Math.Clamp(x, block.Left, block.Right), blockY = Math.Clamp(y, block.Top, block.Bottom);
            double distance = (x - blockX) * (x - blockX) + (y - blockY) * (y - blockY);

            if (distance < nearest)
            {
                nearest = distance;
                bestX = blockX;
                bestY = blockY;
            }
        }

        if (_cellColumns > 0)
        {
            int column = (int)Math.Floor((x - _cellsLeft) / _cellWidth);
            int row = (int)Math.Floor((y - _cellsTop) / _cellHeight);

            int columns = 1 + (int)(size / _cellWidth), rows = 1 + (int)(size / _cellHeight);

            for (int r = row - rows; r <= row + rows; r++)
            {
                for (int c = column - columns; c <= column + columns; c++)
                {
                    if (IsCellBlocked(c, r))
                        Try(CellBlock(c, r));
                }
            }
        }

        for (int i = 0; i < _blockCount; i++)
            Try(_blocks[i]);

        nearX = bestX;
        nearY = bestY;
        return Math.Sqrt(nearest);
    }

    // ---- The grid ----

    private void PrepareMask(Point layerOrigin)
    {
        _maskCell = 2;

        while ((_right - _left) / _maskCell > LargestMask)
            _maskCell *= 2;

        // The places stay where they are while the light moves, so its shadows do not shimmer.
        double firstColumn = Math.Floor((_left + layerOrigin.X) / _maskCell) - 1;
        double firstRow = Math.Floor((_top + layerOrigin.Y) / _maskCell) - 1;
        _maskLeft = firstColumn * _maskCell - layerOrigin.X;
        _maskTop = firstRow * _maskCell - layerOrigin.Y;
        _maskColumns = (int)Math.Ceiling((_right - _maskLeft) / _maskCell) + 1;
        _maskRows = (int)Math.Ceiling((_bottom - _maskTop) / _maskCell) + 1;
        _narrowest = _maskCell * 0.75;
        _mask = ArrayPool<byte>.Shared.Rent(_maskColumns * _maskRows);
        Array.Clear(_mask, 0, _maskColumns * _maskRows);

        _wallBlockColumns = (_maskColumns + BlockSize - 1) / BlockSize;
        EnsureSize(ref _wallBlocks, _wallBlockColumns * ((_maskRows + BlockSize - 1) / BlockSize));
        Array.Clear(_wallBlocks);

        // The tile every place is in.
        _areTilesSmall = _cellColumns > 0 && (_cellWidth < _maskCell * 2 || _cellHeight < _maskCell * 2);
        EnsureSize(ref _columnCells, _maskColumns);
        EnsureSize(ref _rowCells, _maskRows);

        for (int column = 0; column < _maskColumns; column++)
            _columnCells[column] = _cellColumns == 0 ? -1 : (int)Math.Floor((_maskLeft + (column + 0.5) * _maskCell - _cellsLeft) / _cellWidth);

        for (int row = 0; row < _maskRows; row++)
            _rowCells[row] = _cellColumns == 0 ? -1 : (int)Math.Floor((_maskTop + (row + 0.5) * _maskCell - _cellsTop) / _cellHeight);
    }

    private void FillMask(double left, double top, double right, double bottom)
    {
        int first = Math.Max(0, (int)Math.Floor((left - _maskLeft) / _maskCell));
        int last = Math.Min(_maskColumns - 1, (int)Math.Floor((right - _maskLeft) / _maskCell));
        int firstRow = Math.Max(0, (int)Math.Floor((top - _maskTop) / _maskCell));
        int lastRow = Math.Min(_maskRows - 1, (int)Math.Floor((bottom - _maskTop) / _maskCell));

        for (int row = firstRow; row <= lastRow && first <= last; row++)
            Array.Fill(_mask, (byte)255, row * _maskColumns + first, last - first + 1);
    }

    private void AddToMask()
    {
        double blockWidth = _maskCell * BlockSize;
        double blockRadius = blockWidth * 0.5 * Math.Sqrt(2);
        MarkWallBlocks();

        for (int blockRow = 0; blockRow < _maskRows; blockRow += BlockSize)
        {
            int previousShare = -1;     // of the block on the left, when it is the same all over
            int lastRow = Math.Min(blockRow + BlockSize, _maskRows);

            for (int blockColumn = 0; blockColumn < _maskColumns; blockColumn += BlockSize)
            {
                int lastColumn = Math.Min(blockColumn + BlockSize, _maskColumns);
                double middleX = _maskLeft + blockColumn * _maskCell + blockWidth * 0.5;
                double middleY = _maskTop + blockRow * _maskCell + blockWidth * 0.5;
                bool isPlainBlock = !IsInHalfShadow(middleX, middleY, blockRadius);
                bool isUniform = isPlainBlock && !_wallBlocks[blockRow / BlockSize * _wallBlockColumns + blockColumn / BlockSize];
                byte share = 0;

                if (isUniform && previousShare >= 0)
                    share = (byte)previousShare;
                else
                {
                    CollectPieces(middleX, middleY, blockRadius);

                    if (isUniform)
                        share = Share(middleX, middleY);
                }

                previousShare = isUniform ? share : -1;

                if (isUniform)
                {
                    if (share == 0)
                        continue;

                    for (int row = blockRow; row < lastRow; row++)
                    {
                        foreach (ref byte place in _mask.AsSpan(row * _maskColumns + blockColumn, lastColumn - blockColumn))
                            place = Math.Max(place, share);
                    }

                    continue;
                }

                // Away from every half shadow the light changes only at a wall.
                bool canCopy = _blockCount == 0 && !_areTilesSmall && _origins.Count == 1;

                for (int part = 0; part < 4; part++)
                    FillPart(blockColumn + (part & 1) * BlockSize / 2, blockRow + (part >> 1) * BlockSize / 2, isPlainBlock, canCopy);
            }
        }

        for (int i = 0; i < _softFaceCount; i++)
        {
            if (_softFaces[i].SeenFrom <= _softFaces[i].SeenTo)
                LightFace(_softFaces[i]);
        }
    }

    // The blocks a face goes through or touches.
    private void MarkWallBlocks()
    {
        double blockWidth = _maskCell * BlockSize;
        int rows = (_maskRows + BlockSize - 1) / BlockSize;

        for (int i = 0; i < _softFaceCount; i++)
        {
            ref var face = ref _softFaces[i];
            double left = face.IsVertical ? face.Plane : face.From, right = face.IsVertical ? face.Plane : face.To;
            double top = face.IsVertical ? face.From : face.Plane, bottom = face.IsVertical ? face.To : face.Plane;
            int firstColumn = Math.Max(0, (int)Math.Floor((left - Beside - _maskLeft) / blockWidth));
            int lastColumn = Math.Min(_wallBlockColumns - 1, (int)Math.Floor((right + Beside - _maskLeft) / blockWidth));
            int firstRow = Math.Max(0, (int)Math.Floor((top - Beside - _maskTop) / blockWidth));
            int lastRow = Math.Min(rows - 1, (int)Math.Floor((bottom + Beside - _maskTop) / blockWidth));

            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int column = firstColumn; column <= lastColumn; column++)
                    _wallBlocks[row * _wallBlockColumns + column] = true;
            }
        }
    }

    private void FillPart(int firstColumn, int firstRow, bool isPlain, bool canCopy)
    {
        int lastColumn = Math.Min(firstColumn + BlockSize / 2, _maskColumns), lastRow = Math.Min(firstRow + BlockSize / 2, _maskRows);

        if (firstColumn >= lastColumn || firstRow >= lastRow)
            return;

        if (!isPlain && canCopy)
        {
            double half = _maskCell * BlockSize * 0.25;
            int count = CountHalfShadows(
                _maskLeft + firstColumn * _maskCell + half, _maskTop + firstRow * _maskCell + half, half * Math.Sqrt(2), out int edge);

            if (count == 1 && _edges[edge].LitSides != 3 && TryFillHalfShadow(_edges[edge], firstColumn, firstRow, lastColumn, lastRow))
                return;

            isPlain = count == 0;
        }

        isPlain &= canCopy;

        for (int row = firstRow; row < lastRow; row++)
        {
            double placeY = _maskTop + (row + 0.5) * _maskCell;
            int rowStart = row * _maskColumns;

            for (int column = firstColumn; column < lastColumn; column++)
            {
                ref byte place = ref _mask[rowStart + column];

                if (place == 255 || IsCellBlocked(_columnCells[column], _rowCells[row]))
                    continue;

                byte share;

                if (isPlain && column > firstColumn && !IsCellBlocked(_columnCells[column - 1], _rowCells[row]))
                    share = _mask[rowStart + column - 1];
                else if (isPlain && row > firstRow && !IsCellBlocked(_columnCells[column], _rowCells[row - 1]))
                    share = _mask[rowStart + column - _maskColumns];
                else
                    share = Share(_maskLeft + (column + 0.5) * _maskCell, placeY);

                place = Math.Max(place, share);
            }
        }
    }

    // Where the shadow of one edge alone falls. False when it does not: another wall keeps the light away here.
    private bool TryFillHalfShadow(in Edge edge, int firstColumn, int firstRow, int lastColumn, int lastRow)
    {
        double bestLine = double.NegativeInfinity, bestX = 0, bestY = 0;

        for (int corner = 0; corner < 4; corner++)
        {
            int column = (corner & 1) == 0 ? firstColumn : lastColumn - 1, row = (corner & 2) == 0 ? firstRow : lastRow - 1;

            if (IsCellBlocked(_columnCells[column], _rowCells[row]))
                return false;

            double x = _maskLeft + (column + 0.5) * _maskCell, y = _maskTop + (row + 0.5) * _maskCell;
            double line = LineOnDisc(edge, _originX - x, _originY - y);

            if (line > bestLine)
                (bestLine, bestX, bestY) = (line, x, y);
        }

        if (Math.Abs(Share(bestX, bestY) - ShareBelow(bestLine) * 255f) > 2f)
            return false;

        for (int row = firstRow; row < lastRow; row++)
        {
            double toY = _originY - (_maskTop + (row + 0.5) * _maskCell);

            for (int column = firstColumn; column < lastColumn; column++)
            {
                if (IsCellBlocked(_columnCells[column], _rowCells[row]))
                    continue;

                double toX = _originX - (_maskLeft + (column + 0.5) * _maskCell);
                ref byte place = ref _mask[row * _maskColumns + column];
                place = Math.Max(place, (byte)(ShareBelow(LineOnDisc(edge, toX, toY)) * 255f + 0.5f));
            }
        }

        return true;
    }

    // Where the line from a place through an edge meets the disc, from -1 (all hidden) to 1.
    private double LineOnDisc(in Edge edge, double toX, double toY)
    {
        double distance = Math.Sqrt(toX * toX + toY * toY);
        double at = ((edge.X + toX) * toX + (edge.Y + toY) * toY) / distance;
        double aside = toX * edge.Y - toY * edge.X;
        return at <= 0 ? 1 : (edge.LitSides == 1 ? aside : -aside) / Math.Max(_discRadius * at, _narrowest * (distance - at) + Near);
    }

    // A lit face goes on into its blocker, at a right angle, as bright as it is at its surface.
    private void LightFace(in SoftFace face)
    {
        double alongStart = face.IsVertical ? _maskTop : _maskLeft, acrossStart = face.IsVertical ? _maskLeft : _maskTop;
        int alongCount = face.IsVertical ? _maskRows : _maskColumns, acrossCount = face.IsVertical ? _maskColumns : _maskRows;
        double end = face.Plane + face.NormalSign * (face.Depth + _maskCell);
        int firstAcross = Math.Max(0, (int)Math.Floor((Math.Min(face.Plane, end) - acrossStart) / _maskCell));
        int lastAcross = Math.Min(acrossCount - 1, (int)Math.Floor((Math.Max(face.Plane, end) - acrossStart) / _maskCell));

        // Beyond its ends only in the corner of a room.
        double inside = face.Plane + face.NormalSign * Beside, before = face.From - Beside, after = face.To + Beside;
        bool isCornerBefore = face.IsVertical ? TryFindBlock(inside, before, out _) : TryFindBlock(before, inside, out _);
        bool isCornerAfter = face.IsVertical ? TryFindBlock(inside, after, out _) : TryFindBlock(after, inside, out _);
        double seenFrom = face.SeenFrom - face.From >= _maskCell * 2 ? face.SeenFrom : isCornerBefore ? face.From - face.Depth : face.From;
        double seenTo = face.To - face.SeenTo >= _maskCell * 2 ? face.SeenTo : isCornerAfter ? face.To + face.Depth : face.To;
        int firstAlong = Math.Max(0, (int)Math.Floor((seenFrom - alongStart) / _maskCell) - 1);
        int lastAlong = Math.Min(alongCount - 1, (int)Math.Floor((seenTo - alongStart) / _maskCell) + 1);
        double surface = face.Plane - face.NormalSign * Beside;

        double inset = Math.Min(Beside, (face.To - face.From) * 0.25);
        double firstOnFace = face.From + inset, lastOnFace = face.To - inset;
        byte share = 0;
        bool isPlain = false;

        for (int along = firstAlong; along <= lastAlong; along++)
        {
            double place = alongStart + (along + 0.5) * _maskCell;
            double onFace = Math.Clamp(place, firstOnFace, lastOnFace);

            // The same all along a piece of the face, or different from place to place.
            if ((along - firstAlong) % BlockSize == 0)
            {
                double half = _maskCell * BlockSize * 0.5;
                double middle = Math.Clamp(place - _maskCell * 0.5 + half, firstOnFace, lastOnFace);
                double x = face.IsVertical ? surface : middle, y = face.IsVertical ? middle : surface;
                CollectPieces(x, y, half + _maskCell);
                isPlain = !IsInHalfShadow(x, y, half + _maskCell);

                if (isPlain)
                    share = Share(x, y);
            }

            if (!isPlain)
                share = face.IsVertical ? Share(surface, onFace) : Share(onFace, surface);

            if (share == 0)
                continue;

            for (int across = firstAcross; across <= lastAcross; across++)
            {
                double depth = acrossStart + (across + 0.5) * _maskCell;

                if ((depth - face.Plane) * face.NormalSign <= 0)
                    continue;

                ref byte value = ref _mask[face.IsVertical ? along * _maskColumns + across : across * _maskColumns + along];

                if (value >= share)
                    continue;

                bool isInside = face.IsVertical ? IsInBlock(across, along) : IsInBlock(along, across);

                if (isInside)
                    value = share;
                else
                {
                    // Outside of the blocker only the places that the image mixes with the lit face at its edge: in full
                    // darkness, which is not drawn, and close to a corner. Elsewhere it would be a bright line.
                    int side = Math.Sign(onFace - place);
                    int beforeAcross = across - face.NormalSign, beforeAlong = along + side;
                    int behindAcross = side == 0 ? across + face.NormalSign : across, behindAlong = along - side;

                    if (beforeAlong >= 0 && beforeAlong < alongCount && beforeAcross >= 0 && beforeAcross < acrossCount &&
                        behindAlong >= 0 && behindAlong < alongCount && behindAcross >= 0 && behindAcross < acrossCount &&
                        (face.IsVertical ? IsInBlock(beforeAcross, beforeAlong) : IsInBlock(beforeAlong, beforeAcross)))
                    {
                        byte behind = _mask[face.IsVertical ? behindAlong * _maskColumns + behindAcross : behindAcross * _maskColumns + behindAlong];

                        double toCorner = side == 0 ? double.PositiveInfinity : Math.Abs(depth - face.Plane) / _maskCell;

                        if (toCorner < 2 || (value == 0 && (behind == 0 || toCorner < 5)))
                            value = share;
                    }
                }
            }
        }
    }

    private bool IsInBlock(int column, int row)
        => IsCellBlocked(_columnCells[column], _rowCells[row]) ||
            (_blockCount > 0 && TryFindBlock(_maskLeft + (column + 0.5) * _maskCell, _maskTop + (row + 0.5) * _maskCell, out _));

    // How far the nearest blocker is from the center.
    private float FindFirstBlock()
    {
        double nearest = double.PositiveInfinity;

        for (int row = 0; row < _cellRows; row++)
        {
            for (int column = 0; column < _cellColumns; column++)
            {
                if (IsCellBlocked(column, row))
                    Try(CellLeft(column), CellTop(row), CellLeft(column + 1), CellTop(row + 1));
            }
        }

        for (int i = 0; i < _blockCount; i++)
            Try(_blocks[i].Left, _blocks[i].Top, _blocks[i].Right, _blocks[i].Bottom);

        return (float)Math.Sqrt(nearest);

        void Try(double left, double top, double right, double bottom)
        {
            double x = _centerX - Math.Clamp(_centerX, left, right), y = _centerY - Math.Clamp(_centerY, top, bottom);
            nearest = Math.Min(nearest, x * x + y * y);
        }
    }

    // ---- Faces that any point of the disc sees ----

    private void CollectSoftFaces()
    {
        _softFaceCount = 0;

        for (int row = 0; row <= _cellRows && _cellColumns > 0; row++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                double plane = CellTop(row);
                int behind = side > 0 ? row : row - 1, before = side > 0 ? row - 1 : row;

                if ((plane - _originY) * side <= -_discRadius)
                    continue;

                for (int column = 0; column < _cellColumns; column++)
                {
                    int first = column;

                    while (IsCellBlocked(column, behind) && !IsCellBlocked(column, before))
                        column++;

                    if (column > first)
                        AddSoftFace(false, side, plane, CellLeft(first), CellLeft(column), _cellDepthY);
                }
            }
        }

        for (int column = 0; column <= _cellColumns && _cellRows > 0; column++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                double plane = CellLeft(column);
                int behind = side > 0 ? column : column - 1, before = side > 0 ? column - 1 : column;

                if ((plane - _originX) * side <= -_discRadius)
                    continue;

                for (int row = 0; row < _cellRows; row++)
                {
                    int first = row;

                    while (IsCellBlocked(behind, row) && !IsCellBlocked(before, row))
                        row++;

                    if (row > first)
                        AddSoftFace(true, side, plane, CellTop(first), CellTop(row), _cellDepthX);
                }
            }
        }

        for (int i = 0; i < _blockCount; i++)
        {
            var block = _blocks[i];
            AddSoftFace(false, 1, block.Top, block.Left, block.Right, block.DepthY);
            AddSoftFace(false, -1, block.Bottom, block.Left, block.Right, block.DepthY);
            AddSoftFace(true, 1, block.Left, block.Top, block.Bottom, block.DepthX);
            AddSoftFace(true, -1, block.Right, block.Top, block.Bottom, block.DepthX);
        }
    }

    private void AddSoftFace(bool isVertical, int normalSign, double plane, double from, double to, double depth)
    {
        double distance = (plane - (isVertical ? _originX : _originY)) * normalSign;

        if (distance <= -_discRadius || plane <= (isVertical ? _left : _top) || plane >= (isVertical ? _right : _bottom))
            return;

        from = Math.Max(from, isVertical ? _top : _left);
        to = Math.Min(to, isVertical ? _bottom : _right);

        if (to - from <= Near)
            return;

        EnsureSize(ref _softFaces, _softFaceCount + 1);
        _softFaces[_softFaceCount++] = new SoftFace
        {
            IsVertical = isVertical,
            NormalSign = normalSign,
            Plane = plane,
            From = from,
            To = to,
            Depth = depth,
            SeenFrom = double.PositiveInfinity,
            SeenTo = double.NegativeInfinity
        };
    }

    // The ends of rows of faces: only there does a shadow begin. The outline jumps from there to a face behind.
    private void FindEdges()
    {
        for (int i = 0; i < _stretchCount; i++)
        {
            MarkSeen(_stretches[i]);
            AddEdgeBetween(_stretches[i == 0 ? _stretchCount - 1 : i - 1], _stretches[i]);
        }

        // A face that only a part of the disc is in front of: its near end throws a shadow for the other part.
        for (int i = 0; i < _softFaceCount; i++)
        {
            ref var face = ref _softFaces[i];

            if (Math.Abs(face.Plane - (face.IsVertical ? _originX : _originY)) >= _discRadius)
                continue;

            AddEdge(face.IsVertical ? face.Plane : face.From, face.IsVertical ? face.From : face.Plane, 3, double.PositiveInfinity);
            AddEdge(face.IsVertical ? face.Plane : face.To, face.IsVertical ? face.To : face.Plane, 3, double.PositiveInfinity);
        }
    }

    // Both stretches in the order in which the angle grows. False when one goes on where the other ends.
    private bool AddEdgeBetween(in Stretch from, in Stretch to)
    {
        double jumpX = to.StartX - from.EndX, jumpY = to.StartY - from.EndY;

        if (Math.Abs(jumpX) < Near && Math.Abs(jumpY) < Near)
            return false;

        bool isFirstNearer = jumpX * (from.EndX - _originX) + jumpY * (from.EndY - _originY) > 0;
        double farX = (isFirstNearer ? to.StartX : from.EndX) - _originX, farY = (isFirstNearer ? to.StartY : from.EndY) - _originY;

        AddEdge(
            isFirstNearer ? from.EndX : to.StartX,
            isFirstNearer ? from.EndY : to.StartY,
            isFirstNearer ? 1 : 2,
            Math.Sqrt(farX * farX + farY * farY) + _discRadius * 4);
        return true;
    }

    private void AddEdge(double x, double y, int litSides, double reach)
    {
        x -= _originX;
        y -= _originY;

        for (int i = 0; i < _edgeCount; i++)
        {
            ref var known = ref _edges[i];

            if (Math.Abs(known.X - x) > Near || Math.Abs(known.Y - y) > Near)
                continue;

            known.Reach = Math.Max(known.Reach, reach);

            known.LitSides |= litSides;
            return;
        }

        EnsureSize(ref _edges, _edgeCount + 1);
        _edges[_edgeCount++] = new Edge
        {
            X = x,
            Y = y,
            Distance = Math.Sqrt(x * x + y * y),
            Reach = reach,
            LitSides = litSides
        };
    }

    // ---- What only a part of the disc reaches ----

    // Behind an edge the outermost point of the disc sees farther into the shadow than the center does. What it sees
    // there is added to the outline: a fan between the line that touches the disc and the edge, and the one from the
    // center through the edge, moved beside it. With a part of less than 1 it begins at a point nearer to the center.
    // True when another shadow begins in the fan.
    private bool AddFan(Edge edge, int litSide, double part)
    {
        if (edge.Distance <= _discRadius + Near)
            return false;

        var (fromX, fromY) = PointOfDisc(edge, litSide, part);
        double towardsX = edge.X / edge.Distance, towardsY = edge.Y / edge.Distance;

        // In the order in which the angle grows.
        double lineX = edge.X - fromX, lineY = edge.Y - fromY;
        double firstX = litSide > 0 ? lineX : towardsX, firstY = litSide > 0 ? lineY : towardsY;
        double lastX = litSide > 0 ? towardsX : lineX, lastY = litSide > 0 ? towardsY : lineY;
        fromX += _originX;
        fromY += _originY;

        CollectFanFaces(fromX, fromY, firstX, firstY, lastX, lastY);
        int count = 0;
        AddFanAngle(ref count, 0);
        double end = Math.Atan2(firstX * lastY - firstY * lastX, firstX * lastX + firstY * lastY);
        AddFanAngle(ref count, end);

        void AddPoint(double x, double y, ref int size)
        {
            x -= fromX;
            y -= fromY;
            double angle = Math.Atan2(firstX * y - firstY * x, firstX * x + firstY * y);

            if (angle > 0 && angle < end)
                AddFanAngle(ref size, angle);
        }

        for (int i = 0; i < _fanFaceCount; i++)
        {
            ref var face = ref _fanFaces[i];
            AddPoint(face.IsVertical ? face.Plane : face.From, face.IsVertical ? face.From : face.Plane, ref count);
            AddPoint(face.IsVertical ? face.Plane : face.To, face.IsVertical ? face.To : face.Plane, ref count);

            // Only rectangles can overlap.
            for (int j = 0; j < i && _blockCount > 0; j++)
            {
                ref var other = ref _fanFaces[j];

                if (other.IsVertical == face.IsVertical || other.Plane <= face.From || other.Plane >= face.To || face.Plane <= other.From || face.Plane >= other.To)
                    continue;

                AddPoint(face.IsVertical ? face.Plane : other.Plane, face.IsVertical ? other.Plane : face.Plane, ref count);
            }
        }

        Array.Sort(_fanAngles, 0, count);
        double length = Math.Sqrt(firstX * firstX + firstY * firstY);
        firstX /= length;
        firstY /= length;
        _stretchCount = 0;
        int previous = -1;

        for (int i = 0; i + 1 < count; i++)
        {
            if (_fanAngles[i + 1] - _fanAngles[i] <= SameAngle)
                continue;

            var (sin, cos) = Math.SinCos((_fanAngles[i] + _fanAngles[i + 1]) * 0.5);
            int nearest = NearestFanFace(fromX, fromY, firstX * cos - firstY * sin, firstY * cos + firstX * sin);

            if (nearest < 0)
                continue;

            (sin, cos) = Math.SinCos(_fanAngles[i + 1]);
            var (endX, endY) = PointOn(_fanFaces[nearest], fromX, fromY, firstX * cos - firstY * sin, firstY * cos + firstX * sin);

            if (nearest == previous)
            {
                _stretches[_stretchCount - 1].EndX = endX;
                _stretches[_stretchCount - 1].EndY = endY;
                continue;
            }

            (sin, cos) = Math.SinCos(_fanAngles[i]);
            var (startX, startY) = PointOn(_fanFaces[nearest], fromX, fromY, firstX * cos - firstY * sin, firstY * cos + firstX * sin);
            ref var face = ref _fanFaces[nearest];
            EnsureSize(ref _stretches, _stretchCount + 1);
            _stretches[_stretchCount++] = new Stretch
            {
                StartX = startX,
                StartY = startY,
                EndX = endX,
                EndY = endY,
                NormalX = face.IsVertical ? face.NormalSign : 0,
                NormalY = face.IsVertical ? 0 : face.NormalSign,
                Depth = face.Depth
            };
            previous = nearest;
        }

        if (_stretchCount == 0)
            return false;

        bool anyJump = false;
        _outlineCount = 0;
        this.AddPoint(fromX, fromY);

        for (int i = 0; i < _stretchCount; i++)
        {
            ref var stretch = ref _stretches[i];
            MarkSeen(stretch);

            if (i == 0)
            {
                this.AddPoint(stretch.StartX, stretch.StartY);
                this.AddPoint(stretch.StartX + stretch.NormalX * stretch.Depth, stretch.StartY + stretch.NormalY * stretch.Depth);
                continue;
            }

            AddTurn(_stretches[i - 1], stretch);
            anyJump |= AddEdgeBetween(_stretches[i - 1], stretch);
        }

        ref var last = ref _stretches[_stretchCount - 1];
        this.AddPoint(last.EndX + last.NormalX * last.Depth, last.EndY + last.NormalY * last.Depth);
        this.AddPoint(last.EndX, last.EndY);
        _path.AddPoly(_outline.AsSpan(0, _outlineCount), true);
        return anyJump;
    }

    // A point on the line from the center (0) to where a line through the edge touches the disc (1), or beyond the center.
    private (double X, double Y) PointOfDisc(in Edge edge, int litSide, double part)
    {
        double radius = Math.Max(0, _discRadius - Beside * 4), sine = radius / edge.Distance;
        double along = radius * sine * part, aside = radius * Math.Sqrt(1 - sine * sine) * part * litSide;
        return ((along * edge.X - aside * edge.Y) / edge.Distance, (along * edge.Y + aside * edge.X) / edge.Distance);
    }

    // The outermost point of the disc on the lit side that sees the edge: another blocker may cover the rest.
    private double FindOutermost(in Edge edge, int litSide)
    {
        if (edge.Distance <= _discRadius + Near || IsSeenFrom(edge, litSide, 1))
            return 1;

        double hidden = 1, seen = 0.875;

        while (seen >= -1 && !IsSeenFrom(edge, litSide, seen))
        {
            hidden = seen;
            seen -= 0.125;
        }

        if (seen < -1)
            return 0;

        for (int step = 0; step < 5; step++)
        {
            double middle = (hidden + seen) * 0.5;

            if (IsSeenFrom(edge, litSide, middle))
                seen = middle;
            else
                hidden = middle;
        }

        return seen;
    }

    private bool IsSeenFrom(in Edge edge, int litSide, double part)
    {
        var (x, y) = PointOfDisc(edge, litSide, part);
        double lineX = edge.X - x, lineY = edge.Y - y;
        x += _originX;
        y += _originY;

        for (int i = 0; i < _softFaceCount; i++)
        {
            ref var face = ref _softFaces[i];
            double away = face.Plane - (face.IsVertical ? x : y), line = face.IsVertical ? lineX : lineY;

            if (away * face.NormalSign <= 0 || line * face.NormalSign <= 0)
                continue;

            double at = away / line;

            if (at >= 1 - Near)
                continue;

            double along = face.IsVertical ? y + lineY * at : x + lineX * at;

            if (along > face.From + Near && along < face.To - Near)
                return false;
        }

        return true;
    }

    private void AddFanAngle(ref int count, double angle)
    {
        EnsureSize(ref _fanAngles, count + 1);
        _fanAngles[count++] = angle;
    }

    // The faces turned towards a point of the disc that can be in its fan, and the square around the light.
    private void CollectFanFaces(double x, double y, double firstX, double firstY, double lastX, double lastY)
    {
        _fanFaceCount = 0;
        AddFanFace(new SoftFace { NormalSign = -1, Plane = _top, From = _left, To = _right });
        AddFanFace(new SoftFace { NormalSign = 1, Plane = _bottom, From = _left, To = _right });
        AddFanFace(new SoftFace { IsVertical = true, NormalSign = -1, Plane = _left, From = _top, To = _bottom });
        AddFanFace(new SoftFace { IsVertical = true, NormalSign = 1, Plane = _right, From = _top, To = _bottom });

        for (int i = 0; i < _softFaceCount; i++)
        {
            ref var face = ref _softFaces[i];

            if ((face.Plane - (face.IsVertical ? x : y)) * face.NormalSign <= 0)
                continue;

            double startX = (face.IsVertical ? face.Plane : face.From) - x, startY = (face.IsVertical ? face.From : face.Plane) - y;
            double endX = (face.IsVertical ? face.Plane : face.To) - x, endY = (face.IsVertical ? face.To : face.Plane) - y;

            if ((firstX * startY - firstY * startX <= 0 && firstX * endY - firstY * endX <= 0) ||
                (lastX * startY - lastY * startX >= 0 && lastX * endY - lastY * endX >= 0))
                continue;

            AddFanFace(face);
        }
    }

    private void AddFanFace(in SoftFace face)
    {
        EnsureSize(ref _fanFaces, _fanFaceCount + 1);
        _fanFaces[_fanFaceCount++] = face;
    }

    private int NearestFanFace(double x, double y, double directionX, double directionY)
    {
        int nearest = -1;
        double nearestDistance = double.PositiveInfinity;

        for (int i = 0; i < _fanFaceCount; i++)
        {
            ref var face = ref _fanFaces[i];
            double distance = face.IsVertical ? (face.Plane - x) / directionX : (face.Plane - y) / directionY;

            if (!(distance > 0) || distance > nearestDistance + Near || (distance > nearestDistance - Near && face.Depth <= _fanFaces[nearest].Depth))
                continue;

            double along = face.IsVertical ? y + directionY * distance : x + directionX * distance;

            if (along < face.From || along > face.To)
                continue;

            nearest = i;
            nearestDistance = distance;
        }

        return nearest;
    }

    private static (double X, double Y) PointOn(in SoftFace face, double x, double y, double directionX, double directionY)
    {
        double along = face.IsVertical
            ? y + directionY * ((face.Plane - x) / directionX)
            : x + directionX * ((face.Plane - y) / directionY);

        if (!(along - face.From >= Near))
            along = face.From;
        else if (!(face.To - along >= Near))
            along = face.To;

        return face.IsVertical ? (face.Plane, along) : (along, face.Plane);
    }

    private void MarkSeen(in Stretch stretch)
    {
        if (stretch.Depth <= 0)
            return;

        bool isVertical = stretch.NormalX != 0;
        double plane = isVertical ? stretch.StartX : stretch.StartY;
        double start = isVertical ? stretch.StartY : stretch.StartX, end = isVertical ? stretch.EndY : stretch.EndX;

        for (int i = 0; i < _softFaceCount; i++)
        {
            ref var face = ref _softFaces[i];

            if (face.Plane != plane || face.IsVertical != isVertical)
                continue;

            double from = Math.Max(face.From, Math.Min(start, end)), to = Math.Min(face.To, Math.Max(start, end));

            if (from > to)
                continue;

            face.SeenFrom = Math.Min(face.SeenFrom, from);
            face.SeenTo = Math.Max(face.SeenTo, to);
        }
    }

    private bool IsInHalfShadow(double x, double y, double radius) => CountHalfShadows(x, y, radius, out _) > 0;

    // Counts the edges whose half shadow touches a circle: 0, 1, or 2 for more than one.
    private int CountHalfShadows(double x, double y, double blockRadius, out int found)
    {
        int count = 0;
        found = -1;
        double toX = x - _originX, toY = y - _originY;

        for (int i = 0; i < _edgeCount; i++)
        {
            ref var edge = ref _edges[i];
            double edgeX = edge.X, edgeY = edge.Y, distance = edge.Distance;
            double beyond = (toX * edgeX + toY * edgeY) / distance - distance + blockRadius;

            if (beyond < -_discRadius || beyond > edge.Reach - distance + blockRadius * 2)
                continue;

            // The half shadow is as wide as the disc seen through the edge; a little more, as it is seen at an angle.
            double width = Math.Max(0, beyond) * _discRadius / Math.Max(Near, distance - _discRadius) * 1.1 + _narrowest * 1.5 + blockRadius;

            if (Math.Abs(toX * edgeY - toY * edgeX) > width * distance)
                continue;

            found = i;

            if (++count == 2)
                break;
        }

        return count;
    }

    // ---- How much of the disc is seen from a place ----

    // Finds the faces that can be between the disc and any place in a circle.
    private void CollectPieces(double x, double y, double radius)
    {
        _pieceCount = 0;
        double toX = _originX - x, toY = _originY - y;
        double distance = Math.Sqrt(toX * toX + toY * toY);
        double width = Math.Max(radius, _discRadius) + _narrowest * 1.5;

        if (distance > Near)
        {
            toX /= distance;
            toY /= distance;
        }
        else
            toX = 1;

        EnsureSize(ref _pieces, _softFaceCount);

        for (int i = 0; i < _softFaceCount; i++)
        {
            ref var face = ref _softFaces[i];
            double startX = face.IsVertical ? face.Plane : face.From, startY = face.IsVertical ? face.From : face.Plane;
            double endX = face.IsVertical ? face.Plane : face.To, endY = face.IsVertical ? face.To : face.Plane;
            double start = (startX - x) * toX + (startY - y) * toY, end = (endX - x) * toX + (endY - y) * toY;

            if ((start < -radius && end < -radius) || (start > distance + _discRadius && end > distance + _discRadius))
                continue;

            double startAside = (startY - y) * toX - (startX - x) * toY, endAside = (endY - y) * toX - (endX - x) * toY;

            if ((startAside > width && endAside > width) || (startAside < -width && endAside < -width))
                continue;

            _pieces[_pieceCount++] = new FacePiece { StartX = startX, StartY = startY, EndX = endX, EndY = endY };
        }
    }

    private byte Share(double x, double y)
    {
        double toX = _originX - x, toY = _originY - y;
        double distance = Math.Sqrt(toX * toX + toY * toY);

        if (distance <= _discRadius + Near)
            return 255;

        toX /= distance;
        toY /= distance;

        // What is hidden, in half widths of the disc, joined and in order.
        double[] from = _hiddenFrom, to = _hiddenTo;
        int count = 0;

        for (int i = 0; i < _pieceCount; i++)
        {
            ref var piece = ref _pieces[i];
            double start = (piece.StartX - x) * toX + (piece.StartY - y) * toY;
            double end = (piece.EndX - x) * toX + (piece.EndY - y) * toY;

            if ((start <= 0 && end <= 0) || (start >= distance && end >= distance))
                continue;

            double startAside = (piece.StartY - y) * toX - (piece.StartX - x) * toY;
            double endAside = (piece.EndY - y) * toX - (piece.EndX - x) * toY;

            // A face that goes on behind the place hides everything on its side, one that passes the disc ends beside it.
            double first = start > 0 ? OnDisc(start, startAside, end, endAside, distance) : Aside(start, startAside, end, endAside);
            double last = end > 0 ? OnDisc(end, endAside, start, startAside, distance) : Aside(end, endAside, start, startAside);

            if (first > last)
                (first, last) = (last, first);

            if (first >= 1 || last <= -1)
                continue;

            if (first <= -1 && last >= 1)
                return 0;

            // Join it with what is hidden already.
            int at = 0;

            while (at < count && to[at] < first)
                at++;

            int next = at;

            while (next < count && from[next] <= last)
            {
                first = Math.Min(first, from[next]);
                last = Math.Max(last, to[next]);
                next++;
            }

            if (next == at)
            {
                if (count == from.Length)
                    continue;

                for (int j = count; j > at; j--)
                {
                    from[j] = from[j - 1];
                    to[j] = to[j - 1];
                }

                count++;
            }
            else if (next > at + 1)
            {
                int removed = next - at - 1;

                for (int j = next; j < count; j++)
                {
                    from[j - removed] = from[j];
                    to[j - removed] = to[j];
                }

                count -= removed;
            }

            from[at] = first;
            to[at] = last;
        }

        float share = 1f;

        for (int i = 0; i < count; i++)
            share -= ShareBelow(to[i]) - ShareBelow(from[i]);

        return (byte)Math.Clamp(share * 255f + 0.5f, 0f, 255f);
    }

    private static double Aside(double at, double aside, double otherAt, double otherAside)
        => aside + (otherAside - aside) * -at / (otherAt - at) >= 0 ? double.PositiveInfinity : double.NegativeInfinity;

    private double OnDisc(double at, double aside, double otherAt, double otherAside, double distance)
    {
        double clippedAt = at;

        if (at > distance)
        {
            aside += (otherAside - aside) * (at - distance) / (at - otherAt);
            clippedAt = distance;
        }

        return aside * distance / Math.Max(_discRadius * clippedAt, _narrowest * (distance - clippedAt) + Near);
    }

    private static float ShareBelow(double line)
        => line <= -1 ? 0f : line >= 1 ? 1f : DiscShare[(int)((line + 1) * 512)];

    private static float[] MakeDiscShare()
    {
        var shares = new float[1025];

        for (int i = 0; i < shares.Length; i++)
        {
            double line = Math.Clamp((i + 0.5) / 512.0 - 1, -1, 1);
            shares[i] = (float)(0.5 + (line * Math.Sqrt(1 - line * line) + Math.Asin(line)) / Math.PI);
        }

        return shares;
    }
}
