using System;

namespace CodeBrix.GameEngine.Files;

/// <summary>One item of a <see cref="GameFileLoader"/>, as it was when it was asked for.</summary>
/// <param name="Name">The name of the file.</param>
/// <param name="State">How far it is.</param>
/// <param name="BytesReceived">How many bytes have come so far.</param>
/// <param name="BytesExpected">How many it will be; <see langword="null"/> while nobody has said it.</param>
/// <param name="Error">Why it failed; <see langword="null"/> if it did not.</param>
public sealed record GameFileLoadItem(string Name, GameFileLoadState State, long BytesReceived, long? BytesExpected, Exception? Error);
