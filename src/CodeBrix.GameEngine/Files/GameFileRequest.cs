using System;
using System.Threading;

namespace CodeBrix.GameEngine.Files;

/// <summary>What a <see cref="GameFileLoader"/> hands to the function of the game that fetches a file.</summary>
public sealed class GameFileRequest
{
    private readonly Action<long, long?> _report;

    internal GameFileRequest(string name, Action<long, long?> report, CancellationToken cancellationToken)
    {
        Name = name;
        _report = report;
        CancellationToken = cancellationToken;
    }

    /// <summary>Gets the name of the file, so that one function can fetch them all.</summary>
    public string Name { get; }

    /// <summary>Gets the token that is cancelled when the file is no longer wanted. Hand it to everything that waits.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>
    /// Tells how far the file is, for the progress. It may be called often and from any thread. The bytes of a stream are
    /// counted by the loader; there only the total is of use: <c>request.Report(0, length)</c>.
    /// </summary>
    /// <param name="bytesReceived">How many bytes have come so far.</param>
    /// <param name="bytesExpected">How many it will be, if that is known now.</param>
    public void Report(long bytesReceived, long? bytesExpected = null) => _report(bytesReceived, bytesExpected);
}
