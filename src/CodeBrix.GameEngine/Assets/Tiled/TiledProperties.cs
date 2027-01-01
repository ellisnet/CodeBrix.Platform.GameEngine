using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>One custom property of a Tiled map.</summary>
public sealed record TiledProperty
{
    /// <summary>Gets the name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the type the property was written with.</summary>
    public TiledPropertyType Type { get; init; }

    /// <summary>Gets the name of the game's own type (an enumeration or a class of the Tiled project), or <see langword="null"/>.</summary>
    public string? CustomType { get; init; }

    /// <summary>Gets the value as it was written; empty for a <see cref="TiledPropertyType.Class"/>.</summary>
    public string Value { get; init; } = string.Empty;

    /// <summary>Gets the members of a <see cref="TiledPropertyType.Class"/>; empty for every other type.</summary>
    public TiledProperties Members { get; init; } = TiledProperties.Empty;
}

/// <summary>
/// The custom properties of something in a Tiled map: a dictionary of the written values by name, upper and
/// lower case alike, with the types the map gave them.
/// </summary>
/// <remarks>
/// <see cref="GetBool"/>, <see cref="GetInt"/>, <see cref="GetDouble"/> and <see cref="GetColor"/> read a
/// property only if the map wrote it with that type; a text that looks like a number is a text.
/// </remarks>
public sealed class TiledProperties : IReadOnlyDictionary<string, string>
{
    private readonly Dictionary<string, TiledProperty> _properties = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes a new instance of the <see cref="TiledProperties"/> class. Of two with one name the later one counts.</summary>
    /// <param name="properties">The properties.</param>
    /// <exception cref="ArgumentNullException"><paramref name="properties"/> is null.</exception>
    public TiledProperties(IEnumerable<TiledProperty> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        foreach (var property in properties)
            _properties[property.Name] = property;
    }

    private TiledProperties() { }

    /// <summary>Gets a collection without properties.</summary>
    public static TiledProperties Empty { get; } = new();

    /// <summary>Gets the properties themselves, with their types.</summary>
    public IReadOnlyCollection<TiledProperty> Items => _properties.Values;

    /// <summary>
    /// Gives the typed view of a property dictionary, such as <c>TiledObject.Properties</c> or
    /// <c>TiledTileInfo.TileProperties</c>.
    /// </summary>
    /// <param name="properties">The dictionary.</param>
    /// <returns>The same object if it came from a Tiled map; otherwise a copy in which every property is a text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="properties"/> is null.</exception>
    public static TiledProperties From(IReadOnlyDictionary<string, string> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        if (properties is TiledProperties tiled)
            return tiled;

        var copy = new TiledProperties();
        foreach (var (name, value) in properties)
            copy._properties[name] = new TiledProperty { Name = name, Value = value };
        return copy;
    }

    /// <summary>Gives a property.</summary>
    /// <param name="name">The name; upper and lower case are alike.</param>
    /// <returns>The property, or <see langword="null"/> when there is none.</returns>
    public TiledProperty? Find(string name) => _properties.GetValueOrDefault(name);

    /// <summary>Gives the written value of any property but a class.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The value, or <see langword="null"/> when there is no such property.</returns>
    public string? GetString(string name) =>
        Find(name) is { Type: not TiledPropertyType.Class } property ? property.Value : null;

    /// <summary>Gives the value of a <see cref="TiledPropertyType.Bool"/>.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The value, or <see langword="null"/> when there is no such property of that type.</returns>
    public bool? GetBool(string name) =>
        Find(name) is { Type: TiledPropertyType.Bool } property && TryReadBool(property.Value, out bool value) ? value : null;

    /// <summary>Gives the value of a <see cref="TiledPropertyType.Int"/> or a <see cref="TiledPropertyType.Object"/>.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The value, or <see langword="null"/> when there is no such property of that type.</returns>
    public long? GetInt(string name) =>
        Find(name) is { Type: TiledPropertyType.Int or TiledPropertyType.Object } property
        && TryReadInt(property.Value, out long value) ? value : null;

    /// <summary>Gives the value of a <see cref="TiledPropertyType.Float"/> or an <see cref="TiledPropertyType.Int"/>.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The value, or <see langword="null"/> when there is no such property of that type.</returns>
    public double? GetDouble(string name) =>
        Find(name) is { Type: TiledPropertyType.Float or TiledPropertyType.Int } property
        && TryReadDouble(property.Value, out double value) ? value : null;

    /// <summary>Gives the value of a <see cref="TiledPropertyType.Color"/>.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The colour, or <see langword="null"/> when there is no such property of that type or it holds no colour.</returns>
    public GfxColor? GetColor(string name) =>
        Find(name) is { Type: TiledPropertyType.Color } property && TryReadColor(property.Value, out var color) ? color : null;

    /// <inheritdoc/>
    public string this[string key] => _properties[key].Value;

    /// <inheritdoc/>
    public IEnumerable<string> Keys => _properties.Keys;

    /// <inheritdoc/>
    public IEnumerable<string> Values
    {
        get
        {
            foreach (var property in _properties.Values)
                yield return property.Value;
        }
    }

    /// <inheritdoc/>
    public int Count => _properties.Count;

    /// <inheritdoc/>
    public bool ContainsKey(string key) => _properties.ContainsKey(key);

    /// <inheritdoc/>
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out string value)
    {
        value = _properties.TryGetValue(key, out var property) ? property.Value : null;
        return property is not null;
    }

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
    {
        foreach (var (name, property) in _properties)
            yield return new KeyValuePair<string, string>(name, property.Value);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal static bool TryReadBool(string text, out bool value)
    {
        text = text.Trim();
        value = text is "true" or "1";
        return value || text is "false" or "0" or "";
    }

    internal static bool TryReadInt(string text, out long value)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            value = 0;
            return true;
        }

        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
            return true;

        // A whole number in the form of a floating point number, as scripts write it.
        if (!TryReadDouble(text, out double number) || number != Math.Floor(number) || Math.Abs(number) > 1L << 53)
            return false;
        value = (long)number;
        return true;
    }

    internal static bool TryReadDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    // #RRGGBB or #AARRGGBB, the # optional; null for an empty text. False when it is neither.
    internal static bool TryReadColor(string text, out GfxColor? color)
    {
        color = null;
        text = text.Trim();
        if (text.StartsWith('#'))
            text = text[1..];
        if (text.Length == 0)
            return true;
        if (text.Length is not (6 or 8)
            || !uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint argb))
            return false;

        color = new GfxColor(text.Length == 6 ? 0xFF000000u | argb : argb);
        return true;
    }
}
