using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //CodeBrix (not from Gondwana)

/// <summary>
/// Computes the outline of the area a light reaches between its blockers.
/// </summary>
/// <remarks>
/// <para>
/// All blockers are axis-aligned rectangles. Seen from the light, only the faces turned towards it matter. The
/// directions of their ends (and of the points where faces of overlapping rectangles cross) are sorted by angle.
/// Between two neighboring directions exactly one face is the nearest, so no ray has to be sent past a corner, and
/// nothing can leak between two blockers that share a corner. A square around the light closes the outline; the
/// gradient of the light ends inside it.
/// </para>
/// <para>
/// Every visible stretch of a face is then pushed into its blocker, at a right angle to the face. The outline stays
/// one closed line, so there are no seams between the tiles of a wall. In the corner of a room, where two lit faces
/// meet, the square between the two strips is added. At the outer corner of a pillar the strips overlap, which the
/// winding fill rule allows.
/// </para>
/// <para>
/// The arrays are kept, so that a moving light makes no garbage. One instance serves one thread.
/// </para>
/// </remarks>
internal sealed partial class LitAreaBuilder
{
    [ThreadStatic] private static LitAreaBuilder? _shared;

    // The light keeps this distance from a face, so that a torch on a wall sees the wall it is on.
    private const double StandOff = 0.25;

    // Points this near to each other are the same.
    private const double Near = 1e-6;

    // What lies on each side of an edge is looked up this far away from it.
    private const double Beside = 1e-4;

    // Directions this near to each other are the same; at the edge of a large light still far below a pixel.
    private const double SameAngle = 1e-9;

    private struct Block
    {
        public double Left, Top, Right, Bottom;
        public double DepthX, DepthY;
    }

    private struct Face
    {
        public bool IsVertical;
        public double Plane, From, To;      // x and a range of y when vertical, otherwise y and a range of x
        public double Depth;                // 0 for the square around the light
        public int StartDirection, EndDirection;
        public int NextStarting, NextEnding;
        public int ActiveIndex;
    }

    private struct Direction
    {
        public double X, Y;                 // a point in this direction, relative to the light
        public int FirstStarting, FirstEnding;
        public int NearestFace;             // between this direction and the next one
    }

    private struct Stretch
    {
        public double StartX, StartY, EndX, EndY;
        public int NormalX, NormalY;        // away from the light, into the blocker
        public double Depth;
    }

    // Blockers near the light: the rectangles, and a window of the tile grid.
    private Block[] _blocks = new Block[16];
    private int _blockCount;
    private bool[] _cells = new bool[256];
    private int _cellColumns, _cellRows;
    private double _cellsLeft, _cellsTop, _cellWidth, _cellHeight;
    private double _cellDepthX, _cellDepthY;

    // The square around the light.
    private double _left, _top, _right, _bottom;

    private readonly List<(double X, double Y)> _origins = [];
    private double _originX, _originY;
    private readonly List<(double Left, double Top, double Right, double Bottom)> _litBlocks = [];     // the light is in them

    private Face[] _faces = new Face[64];
    private int _faceCount;
    private double[] _angles = new double[128];
    private (double X, double Y)[] _ends = new (double, double)[128];   // face i ends at 2i and 2i + 1; then the crossings
    private int[] _order = new int[128];
    private Direction[] _directions = new Direction[128];
    private int _directionCount;
    private int[] _active = new int[64];
    private int _activeCount;

    private Stretch[] _stretches = new Stretch[64];
    private int _stretchCount;
    private GfxPoint[] _outline = new GfxPoint[128];
    private int _outlineCount;
    private readonly GfxPathBuilder _path = new();

    private double _centerX, _centerY;

    /// <summary>Gets the instance of this thread.</summary>
    internal static LitAreaBuilder Shared => _shared ??= new LitAreaBuilder();

    /// <summary>Gets half the size of the square around a light in which blockers matter.</summary>
    internal static float Reach(float radius) => radius + 1f;

    /// <summary>
    /// Makes the outline of the lit area, in world pixels relative to the center of the light.
    /// </summary>
    /// <returns>A new path, or null when no blocker is near the light.</returns>
    internal GfxPath? Build(DirectLightBlockers blockers, PointF center, float radius)
    {
        if (!Collect(blockers, center, radius))
            return null;

        FindOrigins();

        foreach (var (x, y) in _origins)
            AddOutlineFrom(x, y);

        return _path.Detach();
    }

    // Finds the blockers near the light; false when there is none.
    private bool Collect(DirectLightBlockers blockers, PointF center, float radius)
    {
        double reach = Reach(radius);
        _centerX = center.X;
        _centerY = center.Y;
        _left = _centerX - reach;
        _top = _centerY - reach;
        _right = _centerX + reach;
        _bottom = _centerY + reach;

        bool anyTile = CollectTiles(blockers);
        CollectRectangles(blockers);

        return anyTile || _blockCount > 0;
    }

    private void AddOutlineFrom(double x, double y)
    {
        _originX = x;
        _originY = y;
        CollectFaces();
        SortDirections();
        FindNearestFaces();
        CollectStretches();
        AddOutline();
    }

    // ---- Blockers near the light ----

    private bool CollectTiles(DirectLightBlockers blockers)
    {
        _cellColumns = 0;
        _cellRows = 0;

        if (!blockers.HasTiles)
            return false;

        var layer = blockers.SceneLayer;
        _cellWidth = layer.TileWidth;
        _cellHeight = layer.TileHeight;

        if (_cellWidth <= 0 || _cellHeight <= 0)
            return false;

        _cellDepthX = Math.Min(blockers.FaceDepthPx ?? _cellWidth, _cellWidth);
        _cellDepthY = Math.Min(blockers.FaceDepthPx ?? _cellHeight, _cellHeight);

        // One cell more on each side, so that every face inside the square has both its cells in the window.
        double firstColumn = Math.Floor((_left + layer.OriginPx.X) / _cellWidth) - 1;
        double lastColumn = Math.Floor((_right + layer.OriginPx.X) / _cellWidth) + 1;
        double firstRow = Math.Floor((_top + layer.OriginPx.Y) / _cellHeight) - 1;
        double lastRow = Math.Floor((_bottom + layer.OriginPx.Y) / _cellHeight) + 1;

        if (!layer.WrapHorizontally)
        {
            firstColumn = Math.Max(firstColumn, 0);
            lastColumn = Math.Min(lastColumn, layer.GridColumnCount - 1);
        }

        if (!layer.WrapVertically)
        {
            firstRow = Math.Max(firstRow, 0);
            lastRow = Math.Min(lastRow, layer.GridRowCount - 1);
        }

        if (lastColumn < firstColumn || lastRow < firstRow)
            return false;

        _cellColumns = checked((int)(lastColumn - firstColumn) + 1);
        _cellRows = checked((int)(lastRow - firstRow) + 1);
        _cellsLeft = firstColumn * _cellWidth - layer.OriginPx.X;
        _cellsTop = firstRow * _cellHeight - layer.OriginPx.Y;
        EnsureSize(ref _cells, checked(_cellColumns * _cellRows));

        bool any = false;

        for (int row = 0; row < _cellRows; row++)
        {
            bool rowIsNear = CellTop(row + 1) > _top && CellTop(row) < _bottom;

            for (int column = 0; column < _cellColumns; column++)
            {
                bool blocked = blockers.IsTileBlocked((int)firstColumn + column, (int)firstRow + row);
                _cells[row * _cellColumns + column] = blocked;
                any |= blocked && rowIsNear && CellLeft(column + 1) > _left && CellLeft(column) < _right;
            }
        }

        return any;
    }

    private void CollectRectangles(DirectLightBlockers blockers)
    {
        _blockCount = 0;
        var rectangles = blockers.Rectangles;

        if (rectangles.Count == 0)
            return;

        var layer = blockers.SceneLayer;
        double depthX = blockers.FaceDepthPx ?? layer.TileWidth;
        double depthY = blockers.FaceDepthPx ?? layer.TileHeight;

        for (int i = 0; i < rectangles.Count; i++)
        {
            var bounds = rectangles[i].WorldBounds;

            if (!rectangles[i].Enabled || !(bounds.Width > 0f) || !(bounds.Height > 0f))
                continue;

            if (!layer.WrapHorizontally && !layer.WrapVertically)
            {
                AddRectangle(bounds, depthX, depthY);
                continue;
            }

            var square = RectangleF.FromLTRB((float)_left, (float)_top, (float)_right, (float)_bottom);

            foreach (var offset in layer.GetWrappedOffsets(bounds, square))
                AddRectangle(new RectangleF(bounds.X + offset.X, bounds.Y + offset.Y, bounds.Width, bounds.Height), depthX, depthY);
        }
    }

    private void AddRectangle(RectangleF bounds, double depthX, double depthY)
    {
        double left = bounds.X, top = bounds.Y, right = left + bounds.Width, bottom = top + bounds.Height;

        if (right <= _left || left >= _right || bottom <= _top || top >= _bottom)
            return;

        EnsureSize(ref _blocks, _blockCount + 1);
        _blocks[_blockCount++] = new Block
        {
            Left = left,
            Top = top,
            Right = right,
            Bottom = bottom,
            DepthX = Math.Min(depthX, right - left),
            DepthY = Math.Min(depthY, bottom - top)
        };
    }

    private double CellLeft(int column) => _cellsLeft + column * _cellWidth;

    private double CellTop(int row) => _cellsTop + row * _cellHeight;

    private bool IsCellBlocked(int column, int row)
        => column >= 0 && column < _cellColumns && row >= 0 && row < _cellRows && _cells[row * _cellColumns + column];

    private Block CellBlock(int column, int row) => new()
    {
        Left = CellLeft(column),
        Top = CellTop(row),
        Right = CellLeft(column + 1),
        Bottom = CellTop(row + 1),
        DepthX = _cellDepthX,
        DepthY = _cellDepthY
    };

    // Finds the largest blocker at a point that is not on an edge.
    private bool TryFindBlock(double x, double y, out Block found)
    {
        found = default;
        double size = 0;

        if (_cellColumns > 0)
        {
            int column = (int)Math.Floor((x - _cellsLeft) / _cellWidth);
            int row = (int)Math.Floor((y - _cellsTop) / _cellHeight);

            if (IsCellBlocked(column, row))
            {
                found = CellBlock(column, row);
                size = _cellWidth * _cellHeight;
            }
        }

        for (int i = 0; i < _blockCount; i++)
        {
            ref var block = ref _blocks[i];
            double blockSize = (block.Right - block.Left) * (block.Bottom - block.Top);

            if (blockSize > size && x > block.Left && x < block.Right && y > block.Top && y < block.Bottom)
            {
                found = block;
                size = blockSize;
            }
        }

        return size > 0;
    }

    // ---- The light itself ----

    // The points the light shines from: its center, or, inside a blocker, a point in front of each open side.
    private void FindOrigins()
    {
        _origins.Clear();
        _litBlocks.Clear();

        if (IsOpen(_centerX, _centerY))
        {
            AddOpenPoint(_centerX, _centerY);
            return;
        }

        if (_cellColumns > 0)
        {
            // On the line between two tiles the light is in both of them.
            int column = (int)Math.Floor((_centerX - _cellsLeft) / _cellWidth);
            int row = (int)Math.Floor((_centerY - _cellsTop) / _cellHeight);

            for (int r = row - 1; r <= row; r++)
            {
                for (int c = column - 1; c <= column; c++)
                {
                    if (IsCellBlocked(c, r))
                        ShineOutOf(CellBlock(c, r));
                }
            }
        }

        for (int i = 0; i < _blockCount; i++)
            ShineOutOf(_blocks[i]);
    }

    private void ShineOutOf(in Block block)
    {
        if (_centerX < block.Left || _centerX > block.Right || _centerY < block.Top || _centerY > block.Bottom)
            return;

        // The blocker the light is in is lit all over. It overlaps the areas in front of its open sides a little.
        double left = TryShineFrom(block.Left - StandOff, _centerY) ? block.Left - StandOff : block.Left;
        double right = TryShineFrom(block.Right + StandOff, _centerY) ? block.Right + StandOff : block.Right;
        double top = TryShineFrom(_centerX, block.Top - StandOff) ? block.Top - StandOff : block.Top;
        double bottom = TryShineFrom(_centerX, block.Bottom + StandOff) ? block.Bottom + StandOff : block.Bottom;

        _litBlocks.Add((left, top, right, bottom));
        _outlineCount = 0;
        AddPoint(left, top);
        AddPoint(right, top);
        AddPoint(right, bottom);
        AddPoint(left, bottom);
        _path.AddPoly(_outline.AsSpan(0, _outlineCount), true);
    }

    private bool TryShineFrom(double x, double y)
    {
        if (x <= _left || x >= _right || y <= _top || y >= _bottom || !IsOpen(x, y))
            return false;

        AddOpenPoint(x, y);
        return true;
    }

    // The light must not stand on an edge: it would see neither side of it, and shine through the blocker.
    private void AddOpenPoint(double x, double y)
    {
        var (newX, newY) = StandOffFromFaces(x, y);

        if (IsClear(newX, newY))
            AddOrigin((newX, newY));
        else if (IsClear(x, y))
            AddOrigin((x, y));      // in a gap that is too narrow to stand off
        else
        {
            // Where two blockers touch at a corner the light is on both sides of them.
            for (int side = 0; side < 4; side++)
            {
                double besideX = x + ((side & 1) == 0 ? -2 : 2) * Beside, besideY = y + ((side & 2) == 0 ? -2 : 2) * Beside;

                if (IsClear(besideX, besideY))
                    AddOrigin((besideX, besideY));
            }
        }
    }

    private void AddOrigin((double X, double Y) origin)
    {
        foreach (var other in _origins)
        {
            if (Math.Abs(other.X - origin.X) < Near && Math.Abs(other.Y - origin.Y) < Near)
                return;
        }

        _origins.Add(origin);
    }

    // A point on the edge of a blocker is open when there is no other blocker on the other side of the edge.
    private bool IsOpen(double x, double y)
        => !TryFindBlock(x - Beside, y - Beside, out _)
        || !TryFindBlock(x + Beside, y - Beside, out _)
        || !TryFindBlock(x - Beside, y + Beside, out _)
        || !TryFindBlock(x + Beside, y + Beside, out _);

    // A clear point is neither in a blocker nor on its edge.
    private bool IsClear(double x, double y)
        => !TryFindBlock(x - Beside, y - Beside, out _)
        && !TryFindBlock(x + Beside, y - Beside, out _)
        && !TryFindBlock(x - Beside, y + Beside, out _)
        && !TryFindBlock(x + Beside, y + Beside, out _);

    private (double X, double Y) StandOffFromFaces(double x, double y)
    {
        double newX = x, newY = y;

        if (_cellColumns > 0)
        {
            int column = (int)Math.Floor((x - _cellsLeft) / _cellWidth);
            int row = (int)Math.Floor((y - _cellsTop) / _cellHeight);

            for (int r = row - 1; r <= row + 1; r++)
            {
                for (int c = column - 1; c <= column + 1; c++)
                {
                    if (IsCellBlocked(c, r))
                        StandOffFrom(CellBlock(c, r), x, y, ref newX, ref newY);
                }
            }
        }

        for (int i = 0; i < _blockCount; i++)
            StandOffFrom(_blocks[i], x, y, ref newX, ref newY);

        return (newX, newY);
    }

    private static void StandOffFrom(in Block block, double x, double y, ref double newX, ref double newY)
    {
        if (x >= block.Left && x <= block.Right)
        {
            if (y <= block.Top && y > block.Top - StandOff)
                newY = block.Top - StandOff;
            else if (y >= block.Bottom && y < block.Bottom + StandOff)
                newY = block.Bottom + StandOff;
        }

        if (y >= block.Top && y <= block.Bottom)
        {
            if (x <= block.Left && x > block.Left - StandOff)
                newX = block.Left - StandOff;
            else if (x >= block.Right && x < block.Right + StandOff)
                newX = block.Right + StandOff;
        }
    }

    // ---- Faces turned towards the light ----

    private void CollectFaces()
    {
        _faceCount = 0;
        AddFace(false, _top, _left, _right, 0);
        AddFace(false, _bottom, _left, _right, 0);
        AddFace(true, _left, _top, _bottom, 0);
        AddFace(true, _right, _top, _bottom, 0);

        // The face between two blocked cells is never seen, and faces in one line are one face.
        for (int row = 0; row <= _cellRows && _cellColumns > 0; row++)
        {
            double plane = CellTop(row);

            if (plane <= _top || plane >= _bottom || plane == _originY)
                continue;

            int behind = plane > _originY ? row : row - 1;
            int before = plane > _originY ? row - 1 : row;

            for (int column = 0; column < _cellColumns; column++)
            {
                int first = column;

                while (IsCellBlocked(column, behind) && !IsCellBlocked(column, before))
                    column++;

                if (column > first)
                    AddClippedFace(false, plane, CellLeft(first), CellLeft(column), _cellDepthY);
            }
        }

        for (int column = 0; column <= _cellColumns && _cellRows > 0; column++)
        {
            double plane = CellLeft(column);

            if (plane <= _left || plane >= _right || plane == _originX)
                continue;

            int behind = plane > _originX ? column : column - 1;
            int before = plane > _originX ? column - 1 : column;

            for (int row = 0; row < _cellRows; row++)
            {
                int first = row;

                while (IsCellBlocked(behind, row) && !IsCellBlocked(before, row))
                    row++;

                if (row > first)
                    AddClippedFace(true, plane, CellTop(first), CellTop(row), _cellDepthX);
            }
        }

        for (int i = 0; i < _blockCount; i++)
        {
            var block = _blocks[i];

            if (_originY < block.Top)
                AddClippedFace(false, block.Top, block.Left, block.Right, block.DepthY);
            else if (_originY > block.Bottom)
                AddClippedFace(false, block.Bottom, block.Left, block.Right, block.DepthY);

            if (_originX < block.Left)
                AddClippedFace(true, block.Left, block.Top, block.Bottom, block.DepthX);
            else if (_originX > block.Right)
                AddClippedFace(true, block.Right, block.Top, block.Bottom, block.DepthX);
        }
    }

    private void AddClippedFace(bool isVertical, double plane, double from, double to, double depth)
    {
        double first = isVertical ? _left : _top, last = isVertical ? _right : _bottom;

        if (plane <= first || plane >= last)
            return;

        from = Math.Max(from, isVertical ? _top : _left);
        to = Math.Min(to, isVertical ? _bottom : _right);

        if (to - from > Near)
            AddFace(isVertical, plane, from, to, depth);
    }

    private void AddFace(bool isVertical, double plane, double from, double to, double depth)
    {
        EnsureSize(ref _faces, _faceCount + 1);
        _faces[_faceCount++] = new Face { IsVertical = isVertical, Plane = plane, From = from, To = to, Depth = depth };
    }

    // ---- Directions, sorted by angle ----

    private void SortDirections()
    {
        int count = 0;

        for (int i = 0; i < _faceCount; i++)
        {
            ref var face = ref _faces[i];
            var from = face.IsVertical ? (X: face.Plane, Y: face.From) : (X: face.From, Y: face.Plane);
            var to = face.IsVertical ? (X: face.Plane, Y: face.To) : (X: face.To, Y: face.Plane);

            // The start is the end that comes first as the angle grows.
            double turn = (from.X - _originX) * (to.Y - _originY) - (from.Y - _originY) * (to.X - _originX);
            AddEnd(ref count, turn > 0 ? from : to);
            AddEnd(ref count, turn > 0 ? to : from);
        }

        // Only rectangles can overlap; the faces of the tiles meet at their ends.
        if (_blockCount > 0)
            AddCrossings(ref count);

        for (int i = 0; i < count; i++)
            _order[i] = i;

        Array.Sort(_angles, _order, 0, count);
        EnsureSize(ref _directions, count);
        _directionCount = 0;
        double angle = double.NegativeInfinity;

        for (int i = 0; i < count; i++)
        {
            int end = _order[i];

            if (_angles[i] - angle > SameAngle)
            {
                angle = _angles[i];
                _directions[_directionCount++] = new Direction
                {
                    X = _ends[end].X - _originX,
                    Y = _ends[end].Y - _originY,
                    FirstStarting = -1,
                    FirstEnding = -1,
                    NearestFace = -1
                };
            }

            if (end >= _faceCount * 2)
                continue;

            if ((end & 1) == 0)
                _faces[end >> 1].StartDirection = _directionCount - 1;
            else
                _faces[end >> 1].EndDirection = _directionCount - 1;
        }

        for (int i = 0; i < _faceCount; i++)
        {
            ref var face = ref _faces[i];

            // Seen exactly from the side.
            if (face.StartDirection == face.EndDirection)
                continue;

            face.NextStarting = _directions[face.StartDirection].FirstStarting;
            _directions[face.StartDirection].FirstStarting = i;
            face.NextEnding = _directions[face.EndDirection].FirstEnding;
            _directions[face.EndDirection].FirstEnding = i;
        }
    }

    private void AddEnd(ref int count, (double X, double Y) point)
    {
        if (count == _angles.Length)
        {
            Array.Resize(ref _angles, count * 2);
            Array.Resize(ref _ends, count * 2);
            Array.Resize(ref _order, count * 2);
        }

        double angle = Math.Atan2(point.Y - _originY, point.X - _originX);

        // -180 and 180 degrees are one direction.
        if (angle < SameAngle - Math.PI)
            angle += Math.PI * 2;

        _angles[count] = angle;
        _ends[count++] = point;
    }

    private void AddCrossings(ref int count)
    {
        for (int i = 0; i < _faceCount; i++)
        {
            if (!_faces[i].IsVertical)
                continue;

            for (int j = 0; j < _faceCount; j++)
            {
                if (_faces[j].IsVertical)
                    continue;

                double x = _faces[i].Plane, y = _faces[j].Plane;

                if (x > _faces[j].From && x < _faces[j].To && y > _faces[i].From && y < _faces[i].To)
                    AddEnd(ref count, (x, y));
            }
        }
    }

    // ---- The nearest face in every direction ----

    private void FindNearestFaces()
    {
        _activeCount = 0;
        EnsureSize(ref _active, _faceCount);

        for (int i = 0; i < _faceCount; i++)
        {
            if (_faces[i].EndDirection < _faces[i].StartDirection)
                Activate(i);
        }

        for (int d = 0; d < _directionCount; d++)
        {
            ref var direction = ref _directions[d];

            for (int face = direction.FirstEnding; face >= 0; face = _faces[face].NextEnding)
                Deactivate(face);

            for (int face = direction.FirstStarting; face >= 0; face = _faces[face].NextStarting)
                Activate(face);

            // In the middle between two directions no face begins, ends or crosses another one.
            ref var next = ref _directions[d + 1 < _directionCount ? d + 1 : 0];
            double length = Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y);
            double nextLength = Math.Sqrt(next.X * next.X + next.Y * next.Y);
            double x = direction.X / length + next.X / nextLength;
            double y = direction.Y / length + next.Y / nextLength;

            int nearest = -1;
            double nearestDistance = double.PositiveInfinity;

            for (int i = 0; i < _activeCount; i++)
            {
                ref var face = ref _faces[_active[i]];
                double distance = face.IsVertical ? (face.Plane - _originX) / x : (face.Plane - _originY) / y;

                // Of two faces in one plane the deeper one wins.
                if (distance < nearestDistance - Near || (distance < nearestDistance + Near && face.Depth > _faces[nearest].Depth))
                {
                    nearest = _active[i];
                    nearestDistance = distance;
                }
            }

            direction.NearestFace = nearest;
        }
    }

    private void Activate(int face)
    {
        _faces[face].ActiveIndex = _activeCount;
        _active[_activeCount++] = face;
    }

    private void Deactivate(int face)
    {
        int index = _faces[face].ActiveIndex;
        int last = _active[--_activeCount];
        _active[index] = last;
        _faces[last].ActiveIndex = index;
    }

    // ---- The outline ----

    private void CollectStretches()
    {
        _stretchCount = 0;
        EnsureSize(ref _stretches, _directionCount);

        // Begin where one face takes over from another.
        int first = 0;

        while (first < _directionCount - 1 && _directions[first].NearestFace == _directions[Previous(first)].NearestFace)
            first++;

        for (int step = 0; step < _directionCount;)
        {
            int start = (first + step) % _directionCount;
            int index = _directions[start].NearestFace;

            do
                step++;
            while (step < _directionCount && _directions[(first + step) % _directionCount].NearestFace == index);

            if (index < 0)
                continue;

            ref var face = ref _faces[index];
            var (startX, startY) = PointOn(face, _directions[start]);
            var (endX, endY) = PointOn(face, _directions[(first + step) % _directionCount]);

            _stretches[_stretchCount++] = new Stretch
            {
                StartX = startX,
                StartY = startY,
                EndX = endX,
                EndY = endY,
                NormalX = face.IsVertical ? (face.Plane > _originX ? 1 : -1) : 0,
                NormalY = face.IsVertical ? 0 : (face.Plane > _originY ? 1 : -1),
                Depth = face.Depth
            };
        }
    }

    private int Previous(int direction) => direction == 0 ? _directionCount - 1 : direction - 1;

    private (double X, double Y) PointOn(in Face face, in Direction direction)
    {
        double along = face.IsVertical
            ? _originY + direction.Y * ((face.Plane - _originX) / direction.X)
            : _originX + direction.X * ((face.Plane - _originY) / direction.Y);

        if (!(along - face.From >= Near))
            along = face.From;
        else if (!(face.To - along >= Near))
            along = face.To;

        return face.IsVertical ? (face.Plane, along) : (along, face.Plane);
    }

    private void AddOutline()
    {
        _outlineCount = 0;

        for (int i = 0; i < _stretchCount; i++)
        {
            ref var previous = ref _stretches[i == 0 ? _stretchCount - 1 : i - 1];
            ref var current = ref _stretches[i];
            AddTurn(previous, current);
        }

        _path.AddPoly(_outline.AsSpan(0, _outlineCount), true);
    }

    // Goes from the end of one stretch to the start of the next one.
    private void AddTurn(in Stretch from, in Stretch to)
    {
        double fromX = from.EndX + from.NormalX * from.Depth, fromY = from.EndY + from.NormalY * from.Depth;
        double toX = to.StartX + to.NormalX * to.Depth, toY = to.StartY + to.NormalY * to.Depth;
        double x = to.StartX, y = to.StartY;

        bool isJoined = from.Depth > 0 && to.Depth > 0 && Math.Abs(from.EndX - x) < Near && Math.Abs(from.EndY - y) < Near;

        // The wall goes straight on.
        if (isJoined && from.NormalX == to.NormalX && from.NormalY == to.NormalY)
        {
            AddPoint(fromX, fromY);

            if (from.Depth != to.Depth)
                AddPoint(toX, toY);

            return;
        }

        AddPoint(fromX, fromY);

        // The corner of a room: the first wall goes away from the second one, and there is a blocker in the corner.
        if (isJoined &&
            (from.StartX - x) * to.NormalX + (from.StartY - y) * to.NormalY < 0 &&
            TryFindBlock(x + (from.NormalX + to.NormalX) * Beside, y + (from.NormalY + to.NormalY) * Beside, out var corner))
        {
            int normalX = from.NormalX + to.NormalX, normalY = from.NormalY + to.NormalY;
            double cornerX = x + normalX * Math.Min(corner.DepthX, normalX > 0 ? corner.Right - x : x - corner.Left);
            double cornerY = y + normalY * Math.Min(corner.DepthY, normalY > 0 ? corner.Bottom - y : y - corner.Top);

            AddPoint(from.NormalX != 0 ? cornerX : x, from.NormalX != 0 ? y : cornerY);
            AddPoint(cornerX, cornerY);
            AddPoint(from.NormalX != 0 ? x : cornerX, from.NormalX != 0 ? cornerY : y);
        }
        else
        {
            AddPoint(from.EndX, from.EndY);
            AddPoint(x, y);
        }

        AddPoint(toX, toY);
    }

    private void AddPoint(double x, double y)
    {
        var point = new GfxPoint((float)(x - _centerX), (float)(y - _centerY));

        if (_outlineCount > 0 && _outline[_outlineCount - 1] == point)
            return;

        EnsureSize(ref _outline, _outlineCount + 1);
        _outline[_outlineCount++] = point;
    }

    private static void EnsureSize<T>(ref T[] array, int count)
    {
        if (array.Length < count)
            Array.Resize(ref array, Math.Max(count, array.Length * 2));
    }
}
