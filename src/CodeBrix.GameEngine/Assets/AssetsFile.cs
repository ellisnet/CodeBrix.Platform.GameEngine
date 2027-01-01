using CodeBrix.Compression.Zip; //was previously: using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodeBrix.Json.Extensions.References;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Assets; //was previously: Gondwana.Assets;
/// <summary>
/// Represents an asset file used by the engine, providing functionality to load, manage, and save assets.
/// </summary>
/// <remarks>
/// The <see cref="AssetsFile"/> class allows for the creation, loading, and management of
/// asset files used by the engine. It supports encryption, asset retrieval by type and name, and saving assets
/// to a zip file. Instances of this class are tracked globally and can be accessed via the static
/// <see cref="AllAssetsFiles"/> property.
/// </remarks>
[JsonReferenceable]
public sealed class AssetsFile : IDisposable
{
    private static readonly List<AssetsFile> _allAssetsFiles = new();

    /// <summary>
    /// Gets a read-only list of all instantiated <see cref="AssetsFile"/> instances.
    /// </summary>
    public static IReadOnlyList<AssetsFile> AllAssetsFiles => _allAssetsFiles.AsReadOnly();

    /// <summary>
    /// Releases all assets held by the application and clears the internal collection of asset files.
    /// </summary>
    public static void ClearAll()
    {
        foreach (var assetFile in _allAssetsFiles.ToList())
            assetFile.Dispose();
    }

    private ZipFile? _zipFile;

    // In-memory source of truth.
    // Each entry stores its complete bytes independently of any live ZipFile handle.
    private readonly Dictionary<AssetsFileEntry, byte[]> _zipEntries = new();

    private bool _isLoaded;

    /// <summary>
    /// True once this instance's entries are usable (loaded from disk or newly created).
    /// False on a raw deserialized spec, which carries only path/password metadata.
    /// </summary>
    internal bool IsLoaded => _isLoaded;

    /// <summary>
    /// Strictly validates an existing assets bundle's entry keys and archive integrity.
    /// </summary>
    /// <param name="path">The path of an existing bundle to inspect.</param>
    /// <param name="password">An optional password used to read protected entries. Can be null.</param>
    /// <param name="testData">
    /// <see langword="true"/> (the default) to decompress and verify every payload;
    /// <see langword="false"/> to check the archive structure and the entry keys only.
    /// </param>
    /// <remarks>
    /// Unlike run-time loading — which logs and skips an entry it does not recognise — this method
    /// rejects unrecognised and duplicate entry keys. The bundle is opened read-only and is not
    /// added to <see cref="AllAssetsFiles"/>.
    /// </remarks>
    /// <exception cref="InvalidDataException">
    /// Thrown when an entry key cannot be parsed, names an unknown asset type or an empty asset name,
    /// when two entries resolve to the same key, or when the archive integrity check fails.
    /// </exception>
    public static void Validate(string path, string? password = null, bool testData = true)
    {
        using var stream = File.OpenRead(path);
        Validate(stream, password, testData);
    }

    /// <summary>
    /// Checks the integrity of an assets file in a stream, as <see cref="Validate(string, string, bool)"/> does for a file.
    /// </summary>
    /// <param name="stream">The stream, from where it stands. It need not be able to seek, and stays open.</param>
    /// <param name="password">The password, if the file has one.</param>
    /// <param name="testData">Whether the data of every entry is tested as well.</param>
    /// <exception cref="InvalidDataException">An entry has no proper key, a key is there twice, or the data is damaged.</exception>
    public static void Validate(Stream stream, string? password = null, bool testData = true)
    {
        using var copy = Files.StreamOpener.Copy(stream);
        using var archive = new ZipFile(copy);

        archive.Password = password;

        var keys = new HashSet<AssetsFileEntry>();

        foreach (ZipEntry entry in archive)
        {
            if (!entry.IsFile)
                continue;

            var key = AssetsFileEntry.FromString(entry.Name);

            if (key is null || !Enum.IsDefined(key.AssetType) || string.IsNullOrWhiteSpace(key.AssetName))
                throw new InvalidDataException($"Invalid bundle entry key: {entry.Name}");

            if (!keys.Add(key))
                throw new InvalidDataException($"Duplicate bundle entry key: {entry.Name}");
        }

        if (!archive.TestArchive(testData))
            throw new InvalidDataException("Bundle integrity check failed. Check the password and archive contents.");
    }

    // No registration side effect here: deserializer-created instances are raw specs that
    // EngineState re-loads through LoadOrCreate (which registers). Registering here would
    // leak every raw deserialized spec into the global registry.
    [JsonConstructor]
    internal AssetsFile()
    { }

    /// <summary>
    /// Loads an existing asset file from the specified path or creates a new one if the file does not exist.
    /// </summary>
    /// <param name="path">The file path of the asset file to load or create. Cannot be null, empty, or whitespace.</param>
    /// <param name="password">An optional password used to secure the asset file. Can be null if no password is required.</param>
    /// <param name="encrypt">A value indicating whether the asset file should use encryption. Defaults to <see langword="false"/>.</param>
    /// <returns>An <see cref="AssetsFile"/> instance representing the loaded or newly created asset file.</returns>
    /// <exception cref="ArgumentException">Thrown if <paramref name="path"/> is null, empty, or consists only of whitespace.</exception>
    /// <remarks>
    /// The instance joins <see cref="AllAssetsFiles"/> only when the load succeeds. When the file cannot be read
    /// (a wrong password or a damaged archive) the exception propagates and nothing is registered.
    /// </remarks>
    public static AssetsFile LoadOrCreate(string path, string? password = null, bool encrypt = false)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("path cannot be null or empty.", nameof(path));

        var assetFile = new AssetsFile
        {
            FilePath = path,
            Password = password,
            UseEncryption = encrypt
        };

        if (File.Exists(path))
            assetFile.LoadZip();
        else
            assetFile._isLoaded = true;

        // Registered only once the load succeeded: a bad password or a damaged archive throws
        // above and leaves nothing behind in AllAssetsFiles.
        _allAssetsFiles.Add(assetFile);

        return assetFile;
    }

    /// <summary>
    /// Loads an existing asset bundle from a readable stream, such as an embedded resource, a
    /// packaged app asset or a download.
    /// </summary>
    /// <param name="stream">
    /// The stream holding the bundle, read from its current position to its end. It must be readable;
    /// it does not need to be seekable.
    /// </param>
    /// <param name="password">An optional password used to read a protected bundle. Can be null.</param>
    /// <param name="register">
    /// <see langword="true"/> (the default) to add the loaded instance to <see cref="AllAssetsFiles"/>,
    /// as <see cref="LoadOrCreate"/> does; <see langword="false"/> to keep it to the caller.
    /// </param>
    /// <returns>The loaded <see cref="AssetsFile"/>. Dispose it to release its entries (and unregister it).</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="stream"/> cannot be read.</exception>
    /// <remarks>
    /// <para>
    /// The caller keeps ownership of <paramref name="stream"/>: this method never closes or disposes it,
    /// and every entry is copied into memory before it returns, so the stream may be disposed right away.
    /// Its position afterwards is unspecified.
    /// </para>
    /// <para>
    /// As with <see cref="LoadOrCreate"/>, a failed load (a wrong password or a damaged archive)
    /// propagates its exception and registers nothing.
    /// </para>
    /// <para>
    /// A stream-loaded bundle has no <see cref="FilePath"/>: <see cref="Save"/> throws, an engine
    /// save leaves it out (it could not be reopened on load), and a load that includes the assets
    /// part clears it like any other registered bundle, so load it again afterwards if still needed.
    /// </para>
    /// </remarks>
    public static AssetsFile Load(Stream stream, string? password = null, bool register = true)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (!stream.CanRead)
            throw new ArgumentException("Stream must be readable.", nameof(stream));

        var assetFile = new AssetsFile
        {
            Password = password
        };

        assetFile.LoadZip(stream);

        // Registered only once the load succeeded, as in LoadOrCreate.
        if (register)
            _allAssetsFiles.Add(assetFile);

        return assetFile;
    }

    // For a state that is loaded from a stream: the name is kept as the path, so that the state can be saved again.
    internal static AssetsFile LoadNamed(Stream stream, string name, string? password, bool encrypt)
    {
        var assetFile = Load(stream, password, register: false);
        assetFile.FilePath = name;
        assetFile.UseEncryption = encrypt;
        _allAssetsFiles.Add(assetFile);

        return assetFile;
    }

    /// <summary>
    /// Gets the file path associated with the current instance.
    /// </summary>
    /// <remarks>Empty for a bundle read with <see cref="Load(Stream, string?, bool)"/>.</remarks>
    [JsonInclude]
    public string FilePath { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the password associated with the current instance.
    /// </summary>
    [JsonInclude]
    public string? Password { get; private set; }

    /// <summary>
    /// Gets a value indicating whether encryption is enabled for the current operation.
    /// </summary>
    [JsonInclude]
    public bool UseEncryption { get; private set; }

    private void EnsureLoaded()
    {
        if (!_isLoaded)
            LoadZip();
    }

    private void LoadZip()
    {
        if (_isLoaded)
            return;

        if (string.IsNullOrEmpty(FilePath) || !File.Exists(FilePath))
        {
            _zipFile?.Close();
            _zipFile = null;
            _zipEntries.Clear();
            _isLoaded = true;
            return;
        }

        using var stream = File.OpenRead(FilePath);
        LoadZip(stream);
    }

    // Reads every entry of the archive in 'stream' into memory. The stream stays the caller's:
    // the archive reader is told not to own it, so it is never closed here.
    private void LoadZip(Stream stream)
    {
        if (_isLoaded)
            return;

        MemoryStream? buffered = null;

        try
        {
            Engine.Logger.LogInformation("Loading assets file.");

            _zipFile?.Close();
            _zipFile = null;
            _zipEntries.Clear();

            // The archive reader needs a seekable stream that starts at the archive; anything else
            // (a forward-only stream, or one positioned partway in) is copied into memory first.
            var archiveStream = stream;
            if (!stream.CanSeek || stream.Position != 0)
            {
                buffered = new MemoryStream();
                stream.CopyTo(buffered);
                buffered.Position = 0;
                archiveStream = buffered;
            }

            _zipFile = new ZipFile(archiveStream, leaveOpen: true);

            if (!string.IsNullOrEmpty(Password))
                _zipFile.Password = Password;

            // Force decryption on the first entry so a bad password fails early.
            var testEntry = _zipFile.Cast<ZipEntry>().FirstOrDefault(e => e.IsFile);
            if (testEntry != null)
            {
                using var testStream = _zipFile.GetInputStream(testEntry);
                testStream.ReadByte();
            }

            var formerCursors = new List<(AssetsFileEntry Key, byte[] Data)>();

            foreach (ZipEntry entry in _zipFile)
            {
                if (!entry.IsFile)
                    continue;

                var key = AssetsFileEntry.FromString(entry.Name);
                if (key == null)
                {
                    Engine.Logger.LogWarning("Invalid entry in assets file: {EntryName}", entry.Name);
                    continue;
                }

                using var entryStream = _zipFile.GetInputStream(entry);
                using var ms = new MemoryStream();
                entryStream.CopyTo(ms);

                if (AssetsFileEntry.IsFormerCursorEntry(entry.Name))
                    formerCursors.Add((key, ms.ToArray()));
                else
                    _zipEntries[key] = ms.ToArray();
            }

            // They share the names of the Misc entries now, so one that is taken gets a longer name.
            foreach (var (key, data) in formerCursors)
            {
                if (!_zipEntries.TryAdd(key, data))
                    _zipEntries[new AssetsFileEntry { AssetType = key.AssetType, AssetName = "Cursor_" + key.AssetName }] = data;
            }

            _isLoaded = true;
        }
        catch (ZipException zex)
        {
            Engine.Logger.LogError(zex, "Decryption failed — check password or file integrity.");
            throw;
        }
        catch (Exception ex)
        {
            Engine.Logger.LogError(ex, "Failed to load asset file.");
            throw;
        }
        finally
        {
            // Once contents are buffered, no need to keep the archive open.
            _zipFile?.Close();
            _zipFile = null;
            buffered?.Dispose();
        }
    }

    /// <summary>
    /// Adds an asset file entry to the collection with the specified type, name, and stream factory.
    /// </summary>
    /// <remarks>
    /// If an entry with the same type and name already exists, it will be replaced with the new stream data.
    /// The provided factory is invoked immediately and its contents are buffered in memory.
    /// </remarks>
    /// <param name="type">The type of the asset file to add.</param>
    /// <param name="name">The name of the asset file to add. Cannot be null or empty.</param>
    /// <param name="streamFactory">A factory method that provides a <see cref="Stream"/> for the asset file.</param>
    public void Add(AssetTypes type, string name, Func<Stream> streamFactory)
    {
        if (streamFactory == null)
            throw new ArgumentNullException(nameof(streamFactory));

        EnsureLoaded();

        using var stream = streamFactory();
        Add(type, name, stream);
    }

    /// <summary>
    /// Adds an asset file to the engine with the specified type and file path.
    /// </summary>
    /// <remarks>
    /// The asset is stored using its full file name, including extension, unless an explicit name is provided.
    /// </remarks>
    /// <param name="type">The type of the asset file to add.</param>
    /// <param name="filePath">The full path to the asset file. Must not be null or empty.</param>
    /// <param name="name">The name to use for the asset file. If null, the file name will be used.</param>
    public void Add(AssetTypes type, string filePath, string? name = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be null or empty.", nameof(filePath));

        var nameToUse = name ?? Path.GetFileName(filePath);
        using var stream = File.OpenRead(filePath);
        Add(type, nameToUse, stream);
    }

    /// <summary>
    /// Adds an asset file entry to the collection with the specified type, name, and source stream.
    /// </summary>
    /// <remarks>
    /// The provided <paramref name="stream"/> is read immediately and buffered in memory.
    /// Subsequent access returns a new read-only stream over the buffered bytes.
    /// </remarks>
    /// <param name="type">The type of the asset file to add.</param>
    /// <param name="name">The name of the asset file to add. Cannot be null or empty.</param>
    /// <param name="stream">The source stream containing the asset data. Must be readable.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="name"/> is null or empty.</exception>
    public void Add(AssetTypes type, string name, Stream stream)
    {
        if (stream == null)
            throw new ArgumentNullException(nameof(stream));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Asset name cannot be null or empty.", nameof(name));

        if (!stream.CanRead)
            throw new ArgumentException("Stream must be readable.", nameof(stream));

        EnsureLoaded();

        var key = new AssetsFileEntry
        {
            AssetType = type,
            AssetName = name
        };

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        _zipEntries[key] = ms.ToArray();
    }

    /// <summary>
    /// Removes the specified asset file entry from the collection.
    /// </summary>
    /// <param name="type">The type of the asset file to remove.</param>
    /// <param name="name">The name of the asset file to remove. Cannot be null or empty.</param>
    public void Remove(AssetTypes type, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Asset name cannot be null or empty.", nameof(name));

        EnsureLoaded();

        var key = new AssetsFileEntry
        {
            AssetType = type,
            AssetName = name
        };

        _zipEntries.Remove(key);
    }

    /// <summary>
    /// Gets the stream associated with the specified asset type and name.
    /// </summary>
    /// <param name="type">The type of the asset file to retrieve.</param>
    /// <param name="name">The name of the asset within the specified type.</param>
    /// <returns>A readable stream if found; otherwise, <see langword="null"/>.</returns>
    public Stream? this[AssetTypes type, string name] => Get(type, name);

    /// <summary>
    /// Retrieves a stream for the specified asset type and name.
    /// </summary>
    /// <remarks>
    /// Attempts exact match first, then falls back to base-name matching without extension.
    /// </remarks>
    /// <param name="type">The type of the asset to retrieve.</param>
    /// <param name="name">The name of the asset to retrieve. May include or omit the file extension.</param>
    /// <returns>
    /// A <see cref="Stream"/> containing the asset data if a match is found; otherwise, <see langword="null"/>.
    /// </returns>
    public Stream? Get(AssetTypes type, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        EnsureLoaded();

        var exactKey = new AssetsFileEntry
        {
            AssetType = type,
            AssetName = name
        };

        if (_zipEntries.TryGetValue(exactKey, out var exactData))
            return new MemoryStream(exactData, writable: false);

        var requestedBaseName = Path.GetFileNameWithoutExtension(name);

        var match = _zipEntries.Keys.FirstOrDefault(k =>
            k.AssetType == type &&
            string.Equals(
                Path.GetFileNameWithoutExtension(k.AssetName),
                requestedBaseName,
                StringComparison.OrdinalIgnoreCase));

        return match != null && _zipEntries.TryGetValue(match, out var fallbackData)
            ? new MemoryStream(fallbackData, writable: false)
            : null;
    }

    /// <summary>
    /// Retrieves all entries from the asset file.
    /// </summary>
    /// <returns>An <see cref="IEnumerable{T}"/> containing all entries in the asset file.</returns>
    public IEnumerable<AssetsFileEntry> GetAllEntries()
    {
        EnsureLoaded();
        return _zipEntries.Keys.ToList();
    }

    /// <summary>
    /// Saves the current set of entries to a zip file at the specified file path.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown for a bundle read with <see cref="Load(Stream, string?, bool)"/>, which has no file path to save to.
    /// </exception>
    public void Save()
    {
        if (string.IsNullOrEmpty(FilePath))
            throw new InvalidOperationException("This assets file was loaded from a stream and has no file path to save to.");

        EnsureLoaded();

        // The entries are in memory from here on, so the bundle does not need its file any more, and a
        // failed save loses none of them.
        _zipFile?.Close();
        _zipFile = null;

        Serialization.AtomicFile.Write(FilePath, fs =>
        {
            using var zipStream = new ZipOutputStream(fs) { IsStreamOwner = false };

            if (!string.IsNullOrEmpty(Password))
                zipStream.Password = Password;

            foreach (var (key, data) in _zipEntries)
            {
                var entry = new ZipEntry(key.ToString())
                {
                    DateTime = DateTime.Now
                };

                if (UseEncryption && !string.IsNullOrEmpty(Password))
                    entry.AESKeySize = 256;

                zipStream.PutNextEntry(entry);

                using var inputStream = new MemoryStream(data, writable: false);
                inputStream.CopyTo(zipStream);
                zipStream.CloseEntry();
            }

            zipStream.Finish();
        });

        Engine.Logger.LogInformation(
            "Assets file saved (Encrypted: {Encrypted}).",
            UseEncryption);
    }

    /// <summary>
    /// Releases all resources used by the <see cref="AssetsFile"/> instance.
    /// </summary>
    public void Dispose()
    {
        _zipFile?.Close();
        _zipFile = null;
        _isLoaded = false;
        _zipEntries.Clear();
        _allAssetsFiles.Remove(this);
    }
}