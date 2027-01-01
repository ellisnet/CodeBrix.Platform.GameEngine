using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// The rules for the names of files: the same on every system, so that a name that works on one works on all of them,
/// and no name leads out of the folder it belongs to. An <see cref="IGameStorage"/> checks its names here.
/// </summary>
public static class GameFileName
{
    private static readonly string[] DeviceNames = ["CON", "PRN", "AUX", "NUL"];

    /// <summary>Checks a name such as "Assets/sounds/step.ogg".</summary>
    /// <param name="name">The name.</param>
    /// <param name="parameterName">The parameter to name in the exception; the compiler fills it in.</param>
    /// <exception cref="ArgumentException">The name breaks a rule; the message says which.</exception>
    public static void Check(string name, [CallerArgumentExpression(nameof(name))] string? parameterName = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, parameterName);
        foreach (string part in name.Split('/'))
        {
            if (Problem(part) is { } problem)
                throw new ArgumentException($"\"{name}\" cannot be used as the name of a file: {problem}.", parameterName);
        }
    }

    /// <summary>Checks the name of a folder, such as "saves". An empty text is the top folder.</summary>
    /// <param name="folder">The name of the folder.</param>
    /// <param name="parameterName">The parameter to name in the exception; the compiler fills it in.</param>
    /// <exception cref="ArgumentException">The name breaks a rule; the message says which.</exception>
    public static void CheckFolder(string folder, [CallerArgumentExpression(nameof(folder))] string? parameterName = null)
    {
        ArgumentNullException.ThrowIfNull(folder, parameterName);
        if (folder.Length > 0)
            Check(folder, parameterName);
    }

    /// <summary>Checks a name that must not contain folders.</summary>
    /// <param name="name">The name.</param>
    /// <param name="parameterName">The parameter to name in the exception.</param>
    /// <exception cref="ArgumentException">The name breaks a rule; the message says which.</exception>
    internal static void CheckSinglePart(string name, string parameterName)
    {
        Check(name, parameterName);
        if (name.Contains('/'))
            throw new ArgumentException($"\"{name}\" cannot be used here: it must not contain a slash.", parameterName);
    }

    /// <summary>Gives the path of a checked name in a folder.</summary>
    /// <param name="folder">The full path of the folder.</param>
    /// <param name="name">The name; it was checked.</param>
    /// <returns>The full path.</returns>
    internal static string PathIn(string folder, string name) =>
        Path.Combine(folder, name.Replace('/', Path.DirectorySeparatorChar));

    private static string? Problem(string part)
    {
        if (part.Length == 0)
            return "it starts or ends with a slash, or has two slashes in a row";
        if (part is "." or "..")
            return "\".\" and \"..\" are not allowed";
        if (part.Contains('\\'))
            return "use forward slashes";
        foreach (char c in part)
        {
            if (c is ':' or '*' or '?' or '"' or '<' or '>' or '|' || char.IsControl(c))
                return "it has a character that not every system allows";
        }
        if (part[^1] is '.' or ' ')
            return "no part of it may end with a dot or a space";

        string stem = part.Split('.')[0].TrimEnd();
        bool isPort = stem.Length == 4 && char.IsAsciiDigit(stem[3]) &&
            (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase));
        return isPort || Array.Exists(DeviceNames, device => device.Equals(stem, StringComparison.OrdinalIgnoreCase))
            ? "Windows keeps that name for a device"
            : null;
    }
}
