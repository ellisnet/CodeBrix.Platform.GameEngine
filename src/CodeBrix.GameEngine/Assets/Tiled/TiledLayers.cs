using System;
using System.Collections.Generic;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>A tile layer of a Tiled map.</summary>
/// <remarks>
/// A layer in a layer group has the group's offset, opacity, visibility and parallax already worked in.
/// </remarks>
public sealed record TiledTileLayer
{
    /// <summary>Gets the number the map gave the layer, or 0.</summary>
    public int Id { get; init; }

    /// <summary>Gets the name; empty when it has none.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the position among all layers of the map (tile, object and image layers together), from zero at the bottom.</summary>
    public int DocumentIndex { get; init; }

    /// <summary>Gets the names of the layer groups the layer is in, the outermost first.</summary>
    public IReadOnlyList<string> GroupPath { get; init; } = [];

    /// <summary>Gets the number of columns.</summary>
    public required int Width { get; init; }

    /// <summary>Gets the number of rows.</summary>
    public required int Height { get; init; }

    /// <summary>Gets the column of the map where the first column lies. Other than 0 only in an infinite map.</summary>
    public int StartColumn { get; init; }

    /// <summary>Gets the row of the map where the first row lies. Other than 0 only in an infinite map.</summary>
    public int StartRow { get; init; }

    /// <summary>
    /// Gets the cells row by row, as the map writes them: 0 for an empty cell, otherwise the number of the tile in
    /// the map together with its flips. <see cref="TiledGid"/> takes them apart. The array is not copied.
    /// </summary>
    public required uint[] Gids { get; init; }

    /// <summary>Gets a value indicating whether the layer is visible.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the opacity, from 0 to 1.</summary>
    public float Opacity { get; init; } = 1f;

    /// <summary>Gets how far the layer is drawn to the right of its place, in pixels.</summary>
    public float OffsetX { get; init; }

    /// <summary>Gets how far the layer is drawn below its place, in pixels.</summary>
    public float OffsetY { get; init; }

    /// <summary>Gets how fast the layer moves sideways against the camera; 1 is as fast as the camera.</summary>
    public float ParallaxX { get; init; } = 1f;

    /// <summary>Gets how fast the layer moves up and down against the camera; 1 is as fast as the camera.</summary>
    public float ParallaxY { get; init; } = 1f;

    /// <summary>Gets the colour the tiles are multiplied with, or <see langword="null"/>.</summary>
    public GfxColor? TintColor { get; init; }

    /// <summary>Gets how the cells were written: <c>csv</c>, <c>base64</c>, or an empty text for XML elements.</summary>
    public string Encoding { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the cells were written in chunks, as an infinite map does.</summary>
    public bool IsChunked { get; init; }

    /// <summary>Gets the custom properties of the layer.</summary>
    public TiledProperties Properties { get; init; } = TiledProperties.Empty;

    /// <summary>Gives a cell.</summary>
    /// <param name="column">The column in this layer, from 0.</param>
    /// <param name="row">The row in this layer, from 0.</param>
    /// <returns>The cell as in <see cref="Gids"/>; 0 outside the layer.</returns>
    public uint GidAt(int column, int row)
    {
        if (column < 0 || row < 0 || column >= Width || row >= Height)
            return 0;
        long index = ((long)row * Width) + column;
        return index < Gids.Length ? Gids[index] : 0;
    }
}

/// <summary>An image layer of a Tiled map. The engine draws no image layers; a game can draw the picture itself.</summary>
/// <remarks>
/// A layer in a layer group has the group's offset, opacity, visibility and parallax already worked in.
/// </remarks>
public sealed record TiledImageLayer
{
    /// <summary>Gets the number the map gave the layer, or 0.</summary>
    public int Id { get; init; }

    /// <summary>Gets the name; empty when it has none.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the position among all layers of the map (tile, object and image layers together), from zero at the bottom.</summary>
    public int DocumentIndex { get; init; }

    /// <summary>Gets the names of the layer groups the layer is in, the outermost first.</summary>
    public IReadOnlyList<string> GroupPath { get; init; } = [];

    /// <summary>Gets the picture, or <see langword="null"/> when the layer names none.</summary>
    public TiledImage? Image { get; init; }

    /// <summary>Gets a value indicating whether the layer is visible.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the opacity, from 0 to 1.</summary>
    public float Opacity { get; init; } = 1f;

    /// <summary>Gets how far the layer is drawn to the right of its place, in pixels.</summary>
    public float OffsetX { get; init; }

    /// <summary>Gets how far the layer is drawn below its place, in pixels.</summary>
    public float OffsetY { get; init; }

    /// <summary>Gets how fast the layer moves sideways against the camera; 1 is as fast as the camera.</summary>
    public float ParallaxX { get; init; } = 1f;

    /// <summary>Gets how fast the layer moves up and down against the camera; 1 is as fast as the camera.</summary>
    public float ParallaxY { get; init; } = 1f;

    /// <summary>Gets a value indicating whether the picture is repeated sideways.</summary>
    public bool RepeatX { get; init; }

    /// <summary>Gets a value indicating whether the picture is repeated up and down.</summary>
    public bool RepeatY { get; init; }

    /// <summary>Gets the custom properties of the layer.</summary>
    public TiledProperties Properties { get; init; } = TiledProperties.Empty;
}

/// <summary>The text of a text object of a Tiled map.</summary>
public sealed record TiledText
{
    /// <summary>Gets the text.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Gets the name of the font family, or <see langword="null"/>.</summary>
    public string? FontFamily { get; init; }

    /// <summary>Gets the height of the font in pixels.</summary>
    public float PixelSize { get; init; } = 16f;

    /// <summary>Gets a value indicating whether the text is broken into lines at the edge of the object.</summary>
    public bool Wrap { get; init; }

    /// <summary>Gets the colour.</summary>
    public GfxColor Color { get; init; } = GfxColors.Black;

    /// <summary>Gets a value indicating whether the text is bold.</summary>
    public bool Bold { get; init; }

    /// <summary>Gets a value indicating whether the text is italic.</summary>
    public bool Italic { get; init; }

    /// <summary>Gets where the text stands sideways: <c>left</c>, <c>center</c>, <c>right</c> or <c>justify</c>.</summary>
    public string HorizontalAlignment { get; init; } = "left";

    /// <summary>Gets where the text stands up and down: <c>top</c>, <c>center</c> or <c>bottom</c>.</summary>
    public string VerticalAlignment { get; init; } = "top";
}
