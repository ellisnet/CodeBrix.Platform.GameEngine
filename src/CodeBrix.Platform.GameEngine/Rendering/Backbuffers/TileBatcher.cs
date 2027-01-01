using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;

namespace CodeBrix.Platform.GameEngine.Rendering.Backbuffers; //CodeBrix (not from Gondwana)

/// <summary>
/// Collects tile images and draws all that come from one <see cref="TileAtlas"/> with a single command.
/// </summary>
/// <remarks>
/// The picture is that of drawing the tiles one after the other. Tiles that cover each other therefore wait in one
/// batch only. Tiles that do not cover each other can wait in several, one for each atlas, because their order
/// cannot be seen.
/// </remarks>
internal sealed class TileBatcher
{
    /// <summary>The most tiles in one command. Their corners must be countable in 16 bits.</summary>
    internal const int MaxTiles = 8192;

    private const int MaxBatches = 8;
    private const int CornersPerTile = 4;
    private const int IndicesPerTile = 6;

    private sealed class Batch
    {
        public TileAtlas Atlas = null!;
        public GfxPoint[] Corners = new GfxPoint[64 * CornersPerTile];
        public GfxPoint[] Texels = new GfxPoint[64 * CornersPerTile];
        public int Count;
    }

    private sealed class Buffers(int tiles)
    {
        public readonly GfxPoint[] Corners = new GfxPoint[tiles * CornersPerTile];
        public readonly GfxPoint[] Texels = new GfxPoint[tiles * CornersPerTile];
        public readonly ushort[] Indices = CreateIndices(tiles);
    }

    private readonly List<Batch> _batches = [];
    private int _open;
    private bool _canOverlap;

    // A command takes whole arrays, so there is one set for each power of two.
    private readonly Buffers?[] _buffers = new Buffers?[BitOperations.Log2(MaxTiles) + 1];

    /// <summary>
    /// Adds a tile image. The edges are given one by one, so that neighbours can share them exactly.
    /// </summary>
    /// <param name="canvas">The canvas to draw on when a batch is full or has to be drawn first.</param>
    /// <param name="atlas">The atlas with the image.</param>
    /// <param name="x">The left edge of the image in the atlas.</param>
    /// <param name="y">The upper edge of the image in the atlas.</param>
    /// <param name="left">The left edge on the canvas.</param>
    /// <param name="top">The upper edge on the canvas.</param>
    /// <param name="right">The right edge on the canvas.</param>
    /// <param name="bottom">The lower edge on the canvas.</param>
    /// <param name="canOverlap">Whether the tile can cover others that were added since the last <see cref="Flush"/>.</param>
    public void Add(
        GfxCanvas canvas, TileAtlas atlas, int x, int y, float left, float top, float right, float bottom, bool canOverlap)
    {
        var batch = BatchFor(canvas, atlas, canOverlap);

        if (batch.Count == MaxTiles)
        {
            Draw(canvas, batch);
        }
        else if (batch.Count * CornersPerTile == batch.Corners.Length)
        {
            Array.Resize(ref batch.Corners, batch.Corners.Length * 2);
            Array.Resize(ref batch.Texels, batch.Texels.Length * 2);
        }

        int at = batch.Count++ * CornersPerTile;
        var corners = batch.Corners.AsSpan(at, CornersPerTile);
        corners[0] = new GfxPoint(left, top);
        corners[1] = new GfxPoint(right, top);
        corners[2] = new GfxPoint(right, bottom);
        corners[3] = new GfxPoint(left, bottom);
        float nearX = x + atlas.TexelNudge;
        float nearY = y + atlas.TexelNudge;
        float farX = nearX + atlas.FrameWidth;
        float farY = nearY + atlas.FrameHeight;
        var texels = batch.Texels.AsSpan(at, CornersPerTile);
        texels[0] = new GfxPoint(nearX, nearY);
        texels[1] = new GfxPoint(farX, nearY);
        texels[2] = new GfxPoint(farX, farY);
        texels[3] = new GfxPoint(nearX, farY);
    }

    private Batch BatchFor(GfxCanvas canvas, TileAtlas atlas, bool canOverlap)
    {
        canOverlap |= _canOverlap;

        if (!canOverlap || _open == 1)
        {
            for (int i = 0; i < _open; i++)
            {
                if (ReferenceEquals(_batches[i].Atlas, atlas))
                {
                    _canOverlap = canOverlap;
                    return _batches[i];
                }
            }
        }

        if (canOverlap || _open == MaxBatches)
            Flush(canvas);

        // After a flush nothing is left that an earlier tile could cover.
        _canOverlap = canOverlap;

        if (_open == _batches.Count)
            _batches.Add(new Batch());

        var batch = _batches[_open++];
        batch.Atlas = atlas;
        return batch;
    }

    /// <summary>
    /// Draws everything that waits. Call it before anything else is drawn, and before the canvas is transformed,
    /// clipped or restored.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    public void Flush(GfxCanvas canvas)
    {
        for (int i = 0; i < _open; i++)
        {
            Draw(canvas, _batches[i]);
            _batches[i].Atlas = null!;
        }

        _open = 0;
        _canOverlap = false;
    }

    /// <summary>Forgets everything that waits.</summary>
    public void Clear()
    {
        for (int i = 0; i < _open; i++)
        {
            _batches[i].Count = 0;
            _batches[i].Atlas = null!;
        }

        _open = 0;
        _canOverlap = false;
    }

    private void Draw(GfxCanvas canvas, Batch batch)
    {
        int done = 0;

        while (done < batch.Count)
        {
            int left = batch.Count - done;

            // The largest power of two that is full; the last command is filled up with tiles of no size.
            int size = left < 64 ? (int)BitOperations.RoundUpToPowerOf2((uint)left) : 1 << BitOperations.Log2((uint)left);
            var buffers = _buffers[BitOperations.Log2((uint)size)] ??= new Buffers(size);
            int corners = Math.Min(left, size) * CornersPerTile;
            Array.Copy(batch.Corners, done * CornersPerTile, buffers.Corners, 0, corners);
            Array.Copy(batch.Texels, done * CornersPerTile, buffers.Texels, 0, corners);
            Array.Clear(buffers.Corners, corners, buffers.Corners.Length - corners);
            Array.Clear(buffers.Texels, corners, buffers.Texels.Length - corners);

            using var vertices = GfxVertices.CreateCopy(
                GfxVertexMode.Triangles, buffers.Corners, buffers.Texels, null!, buffers.Indices);
            batch.Atlas.Draw(canvas, vertices);
            done += Math.Min(left, size);
        }

        batch.Count = 0;
    }

    private static ushort[] CreateIndices(int tiles)
    {
        var indices = new ushort[tiles * IndicesPerTile];

        for (int i = 0; i < tiles; i++)
        {
            int at = i * IndicesPerTile;
            int corner = i * CornersPerTile;
            indices[at] = (ushort)corner;
            indices[at + 1] = (ushort)(corner + 1);
            indices[at + 2] = (ushort)(corner + 2);
            indices[at + 3] = (ushort)corner;
            indices[at + 4] = (ushort)(corner + 2);
            indices[at + 5] = (ushort)(corner + 3);
        }

        return indices;
    }
}
