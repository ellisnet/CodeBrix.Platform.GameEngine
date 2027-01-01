using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using System.Text.Json.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Navigation; //was previously: Gondwana.Navigation;
/// <summary>
/// Sides of a cell of a map; values can be combined. Which sides have a neighbor depends on the
/// coordinate system of the layer: a square map has all eight, a hexagonal one six of them.
/// </summary>
[Flags]
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NavigationDirections
{
    /// <summary>No sides.</summary>
    None = 0,

    /// <summary>North.</summary>
    N = 1 << (int)CardinalDirections.N,

    /// <summary>Northeast.</summary>
    NE = 1 << (int)CardinalDirections.NE,

    /// <summary>East.</summary>
    E = 1 << (int)CardinalDirections.E,

    /// <summary>Southeast.</summary>
    SE = 1 << (int)CardinalDirections.SE,

    /// <summary>South.</summary>
    S = 1 << (int)CardinalDirections.S,

    /// <summary>Southwest.</summary>
    SW = 1 << (int)CardinalDirections.SW,

    /// <summary>West.</summary>
    W = 1 << (int)CardinalDirections.W,

    /// <summary>Northwest.</summary>
    NW = 1 << (int)CardinalDirections.NW,

    /// <summary>All available sides.</summary>
    All = N | NE | E | SE | S | SW | W | NW
}
