using System.Text.Json.Serialization;

namespace RSipe.Lib.Health;

public enum HealthStatus
{
    [JsonStringEnumMemberName("ok")]
    Ok,

    [JsonStringEnumMemberName("unavailable")]
    Unavailable,
}
