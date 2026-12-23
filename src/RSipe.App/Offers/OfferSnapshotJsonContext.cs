using System.Text.Json;
using System.Text.Json.Serialization;
using RSipe.Lib.Offers;

namespace RSipe.App.Offers;

/// <summary>
/// The JSON of the offers snapshot file, which only the server reads and writes. It has its own context next to
/// <see cref="RSipeJsonContext"/> so the client does not download the snapshot's types: the shared context's
/// types all ride along in the client's first download. The options match <see cref="RSipeJsonContext"/>, so the
/// file keeps its format.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(OfferSnapshotFile))]
public sealed partial class OfferSnapshotJsonContext : JsonSerializerContext;
