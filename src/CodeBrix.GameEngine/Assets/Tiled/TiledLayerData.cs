using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>
/// Reads the cells of the tile layers of one map. Every size is checked before memory is taken for it, and
/// packed data is unpacked only as far as the layer has cells.
/// </summary>
internal sealed class TiledLayerData(TiledXml document, TiledWarnings warnings)
{
    private const string SupportedEncodings =
        "supported encodings are CSV and base64 (uncompressed, zlib or gzip), and XML elements";

    private long _cellsLeft = TiledMap.MaxMapCells;

    /// <summary>Reads the cells of a layer.</summary>
    /// <param name="layer">The layer element.</param>
    /// <param name="name">The name of the layer.</param>
    /// <param name="infinite">Whether the map is infinite.</param>
    /// <returns>A layer with its place, size and cells, and nothing else.</returns>
    public TiledTileLayer Read(XElement layer, string name, bool infinite)
    {
        string where = $"layer '{name}'";
        var data = TiledXml.Child(layer, "data") ?? throw document.Error($"{where} carries no tile data.");
        string encoding = (TiledXml.Text(data, "encoding") ?? string.Empty).Trim().ToLowerInvariant();

        if (infinite || TiledXml.Child(data, "chunk") is not null)
            return ReadChunks(data, encoding, where);

        int width = document.Size(layer, "width");
        int height = document.Size(layer, "height");
        int count = TakeCells(width, height, ref _cellsLeft, where);
        return new TiledTileLayer
        {
            Width = width,
            Height = height,
            Encoding = encoding,
            Gids = ReadCells(data, encoding, TiledXml.Text(data, "compression"), count, where),
        };
    }

    private TiledTileLayer ReadChunks(XElement data, string encoding, string where)
    {
        var chunks = new List<(int X, int Y, int Width, int Height, uint[] Cells)>();
        long left = TiledMap.MaxLayerCells; // all chunks together must fit one layer, wherever they lie
        foreach (var chunk in data.Elements().Where(element => element.Name.LocalName == "chunk"))
        {
            int width = document.Size(chunk, "width");
            int height = document.Size(chunk, "height");
            int count = TakeCells(width, height, ref left, $"{where} in a chunk");
            chunks.Add((
                document.Int(chunk, "x") ?? 0,
                document.Int(chunk, "y") ?? 0,
                width,
                height,
                ReadCells(chunk, encoding, TiledXml.Text(data, "compression"), count, where)));
        }

        if (chunks.Count == 0)
            return new TiledTileLayer { Width = 0, Height = 0, Encoding = encoding, IsChunked = true, Gids = [] };

        // In 64 bits: chunks that lie far apart must not wrap round.
        int startColumn = chunks.Min(chunk => chunk.X);
        int startRow = chunks.Min(chunk => chunk.Y);
        long columns = chunks.Max(chunk => (long)chunk.X + chunk.Width) - startColumn;
        long rows = chunks.Max(chunk => (long)chunk.Y + chunk.Height) - startRow;
        var cells = new uint[TakeCells(columns, rows, ref _cellsLeft, $"{where} with the box round its chunks")];
        foreach (var chunk in chunks)
        {
            for (int row = 0; row < chunk.Height; row++)
            {
                long target = ((chunk.Y - (long)startRow + row) * columns) + chunk.X - startColumn;
                Array.Copy(chunk.Cells, (long)row * chunk.Width, cells, target, chunk.Width);
            }
        }

        return new TiledTileLayer
        {
            Width = (int)columns,
            Height = (int)rows,
            StartColumn = startColumn,
            StartRow = startRow,
            Encoding = encoding,
            IsChunked = true,
            Gids = cells,
        };
    }

    // Checks the size against what one layer and what is left of the map may hold.
    private int TakeCells(long columns, long rows, ref long left, string where)
    {
        if (columns > TiledMap.MaxLayerCells || rows > TiledMap.MaxLayerCells || columns * rows > TiledMap.MaxLayerCells)
        {
            throw document.Error(
                $"{where} is {columns} x {rows} cells, more than the {TiledMap.MaxLayerCells} cells the engine reads " +
                "into one layer.");
        }

        left -= columns * rows;
        if (left < 0)
        {
            throw document.Error(
                $"{where} goes over the limit: the layers hold more than the {TiledMap.MaxMapCells} cells the engine " +
                $"reads from one map, or the chunks of one layer more than {TiledMap.MaxLayerCells}.");
        }

        return (int)(columns * rows);
    }

    private uint[] ReadCells(XElement data, string encoding, string? compression, int count, string where)
    {
        return encoding switch
        {
            "csv" => ReadCsv(data.Value, count, where),
            "base64" => ReadBase64(data.Value, compression, count, where),
            "" => ReadElements(data, compression, count, where),
            _ => throw document.Error($"{where} stores its tiles with the '{encoding}' encoding; {SupportedEncodings}."),
        };
    }

    private uint[] ReadCsv(string text, int count, string where)
    {
        var rest = text.AsSpan().Trim();
        if (rest.EndsWith(","))
            rest = rest[..^1];

        long values = rest.IsEmpty ? 0 : rest.Count(',') + 1L;
        if (values != count)
            throw document.Error($"{where} holds {values} tile values but its size calls for {count}.");

        var cells = new uint[count];
        for (int index = 0; index < count; index++)
        {
            int comma = rest.IndexOf(',');
            var value = (comma < 0 ? rest : rest[..comma]).Trim();
            if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out cells[index]))
                throw document.Error($"{where} holds the tile value '{value}', which is not a global tile id.");
            rest = comma < 0 ? default : rest[(comma + 1)..];
        }

        return cells;
    }

    private uint[] ReadElements(XElement data, string? compression, int count, string where)
    {
        if (!string.IsNullOrWhiteSpace(compression))
            throw document.Error($"{where} compresses its tile data with '{compression}' but names no encoding; {SupportedEncodings}.");

        var cells = new uint[count];
        int values = 0;
        foreach (var tile in data.Elements().Where(element => element.Name.LocalName == "tile"))
        {
            if (values == count)
                throw document.Error($"{where} holds more tiles than its {count} cells.");
            cells[values++] = document.Gid(tile, "gid");
        }

        if (values < count)
            warnings.Add($"Layer data of {where} holds {values} of its {count} cells; the rest were left empty.");
        return cells;
    }

    private uint[] ReadBase64(string text, string? compression, int count, string where)
    {
        string packing = (compression ?? string.Empty).Trim().ToLowerInvariant();
        if (packing is not ("" or "zlib" or "gzip"))
            throw document.Error($"{where} compresses its tile data with '{compression}'; {SupportedEncodings}.");

        byte[] data;
        try
        {
            // The padding at the end may be missing.
            int characters = text.Count(character => !char.IsWhiteSpace(character));
            data = Convert.FromBase64String(characters % 4 == 0 ? text : text + new string('=', 4 - (characters % 4)));
        }
        catch (FormatException exception)
        {
            throw document.Error($"{where} holds tile data that is not valid base64.", exception);
        }

        if (packing.Length > 0)
            data = Unpack(data, packing, count * 4, where);
        if (data.Length != count * 4)
            throw document.Error($"{where} holds {data.Length} bytes of tile data but its size calls for {count * 4}.");

        var cells = new uint[count];
        for (int index = 0; index < count; index++)
            cells[index] = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(index * 4, 4));
        return cells;
    }

    // Reads the expected bytes and one more: what is packed can be far larger than the file.
    private byte[] Unpack(byte[] packed, string packing, int length, string where)
    {
        var source = new MemoryStream(packed);
        using Stream stream = packing == "zlib"
            ? new ZLibStream(source, CompressionMode.Decompress)
            : new GZipStream(source, CompressionMode.Decompress);
        try
        {
            var data = new byte[length];
            int read = stream.ReadAtLeast(data, length, throwOnEndOfStream: false);
            if (read < length)
                return data[..read];
            if (stream.ReadByte() >= 0)
                throw document.Error($"{where} holds more tile data than the {length} bytes its size calls for.");
            return data;
        }
        catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
        {
            throw document.Error($"{where} holds tile data that could not be decompressed.", exception);
        }
    }
}
