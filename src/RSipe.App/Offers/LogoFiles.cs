using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using RSipe.Lib.Offers;

namespace RSipe.App.Offers;

/// <summary>
/// The store logos, kept as files in the data folder and served from the app's own address to signed-in members.
/// The code holds a Wikimedia Commons file name and a SHA-256 per logo, never the logo itself: a download that does
/// not match its hash is refused, and the chain's name shows in its place. A kept file that does not match its hash
/// counts as missing, so the next run fetches the logo again. A logo is fetched at most once a minute; the fetch
/// service keeps that pace.
/// </summary>
public sealed class LogoFiles
{
    public enum State
    {
        Missing,
        Available,
        Refused,
    }

    public sealed record Logo(string ChainKey, string FileName, string Sha256, string ContentType);

    /// <summary>The chains with a logo, with the Commons file name and the hash of the file as it was fetched on 2026-12-23.</summary>
    public static readonly Logo[] All =
    [
        new("albert_heijn", "Albert Heijn Logo.svg", "39cf512b838f3b3eb18504771264a991eff185477f5276a2156f25f91b6531f5", "image/svg+xml"),
        new("jumbo", "Jumbo Logo.svg", "acc8a922a8d3e52daf2fa0d70f45dfb620fb809e305759b2b6f73d16710263df", "image/svg+xml"),
        new("lidl", "Lidl-Logo.svg", "d49ff220dd6b17ca8660ed574b5664cc1cc7fec1ca0751057659dc10f3f30d54", "image/svg+xml"),
        new("plus", "PLUS supermarket logo.svg", "d5604113a4bc29660c2ef701eb0e6fe14ea07bac752b4bbad08fd03ea82dcc91", "image/svg+xml"),
        new("aldi", "AldiNord-WorldwideLogo.svg", "163ac3fa2348ce652c75832f050f14b0f5d01df406530b93349bb3d2f0a2a56e", "image/svg+xml"),
        new("dirk", "Logo of Dirk.svg", "2cbdfe0948c91844704fbd3360c577f0ae68ed4b3ec7b48b574281e492a2e565", "image/svg+xml"),
        new("vomar", "Logo Vomar.svg", "6d671aeb51eacac642e5283f13e9fb3af227dca5c9b467a94450bf53545e04be", "image/svg+xml"),
        new("hoogvliet", "Hoogvliet logo.png", "a9e199645d5d65f4427f3ddd39be95b70fd758aae09c973f3acda0a666e4b4c0", "image/png"),
        new("dekamarkt", "Logo of Dekamarkt.svg", "5c4932e9faa2f9d7bbd2824d78dfc85695769c0e74f00fc25680de4a5fc44584", "image/svg+xml"),
        new("spar", "SPAR Logo.svg", "bb741613cd7368d2a3f862851db07f8ed13774d0e77c25ed12292e9a98f7a36b", "image/svg+xml"),
        new("boons_markt", "Boon's Markt logo (2015).png", "53501a446b40ffd618eeb9871e9b79ac924527f74f374a5c05bf91c7436df8cf", "image/png"),
        new("ekoplaza", "Logo of Ekoplaza.svg", "40ec6841c0c00acc7b6ff7c78da36f894a396ba8214a5bb96831f4065d690ed7", "image/svg+xml"),
        new("amazing_oriental", "Logo of Amazing Oriental.svg", "5454cae23db02c812cb4519e28b2d1d39b1519721b3ba53ea816dbcd4b64f53e", "image/svg+xml"),
        new("coop", "Coop Logo.svg", "aa4b6fa6bf0e01f43aed47e12dbe4e378b39a9d7bb33450052b429e9ed9c7588", "image/svg+xml"),
    ];

    private readonly string _folder;
    private readonly ILogger<LogoFiles> _logger;
    private readonly IReadOnlyList<Logo> _logos;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, State> _states = [];

    public LogoFiles(string folder, ILogger<LogoFiles> logger)
        : this(folder, logger, All)
    {
    }

    // A test brings its own logos, with the hash of its own bytes.
    internal LogoFiles(string folder, ILogger<LogoFiles> logger, IReadOnlyList<Logo> logos)
    {
        _folder = folder;
        _logger = logger;
        _logos = logos;
        foreach (var logo in logos)
        {
            if (!File.Exists(Path(logo)))
            {
                _states[logo.ChainKey] = State.Missing;
                continue;
            }

            if (Verify(logo))
            {
                _states[logo.ChainKey] = State.Available;
                continue;
            }

            _logger.LogWarning("The logo file of {Chain} does not match its hash; it is fetched again", logo.ChainKey);
            _states[logo.ChainKey] = State.Missing;
        }
    }

    /// <summary>The logos this store keeps, in the order they are fetched.</summary>
    public IReadOnlyList<Logo> Logos => _logos;

    /// <summary>True when the chain's logo file is kept and matches its hash, so the page can show it.</summary>
    public bool IsAvailable(string chainKey)
    {
        lock (_gate)
        {
            return _states.TryGetValue(chainKey, out var state) && state == State.Available;
        }
    }

    /// <summary>True when the chain's logo still needs a fetch.</summary>
    public bool NeedsFetch(string chainKey)
    {
        lock (_gate)
        {
            return _states.TryGetValue(chainKey, out var state) && state == State.Missing;
        }
    }

    /// <summary>The logo's bytes and content type, or null when the chain has none or its file was refused.</summary>
    public (byte[] Bytes, string ContentType)? Read(string chainKey)
    {
        var logo = _logos.FirstOrDefault(candidate => candidate.ChainKey == chainKey);
        if (logo is null)
        {
            return null;
        }

        lock (_gate)
        {
            if (!_states.TryGetValue(chainKey, out var state) || state != State.Available)
            {
                return null;
            }
        }

        try
        {
            return (File.ReadAllBytes(Path(logo)), logo.ContentType);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("A logo file could not be read: {Error}", exception.GetType().Name);
            return null;
        }
    }

    /// <summary>
    /// Keeps downloaded bytes when they match the logo's hash, and refuses them when they do not. A refused
    /// download writes no file and stays refused until the app restarts; the next run then tries again.
    /// </summary>
    public void Store(string chainKey, byte[] bytes)
    {
        var logo = _logos.First(candidate => candidate.ChainKey == chainKey);
        if (!HashesMatch(logo, bytes))
        {
            _logger.LogWarning("The logo of {Chain} does not match its hash; it is refused", chainKey);
            lock (_gate)
            {
                _states[chainKey] = State.Refused;
            }

            return;
        }

        try
        {
            Directory.CreateDirectory(_folder);
            var temporary = Path(logo) + ".tmp";
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, Path(logo), overwrite: true);
            lock (_gate)
            {
                _states[chainKey] = State.Available;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("A logo file could not be written: {Error}", exception.GetType().Name);
        }
    }

    private bool Verify(Logo logo)
    {
        try
        {
            return HashesMatch(logo, File.ReadAllBytes(Path(logo)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool HashesMatch(Logo logo, byte[] bytes) =>
        string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), logo.Sha256, StringComparison.OrdinalIgnoreCase);

    private string Path(Logo logo) => System.IO.Path.Combine(_folder, logo.ChainKey + System.IO.Path.GetExtension(logo.FileName));
}
