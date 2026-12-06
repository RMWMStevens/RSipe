using System.Text.Json.Serialization;

namespace RSipe.Lib.Health;

[JsonConverter(typeof(JsonStringEnumConverter<HealthStatus>))]
public enum HealthStatus
{
    [JsonStringEnumMemberName("ok")]
    Ok,

    [JsonStringEnumMemberName("unavailable")]
    Unavailable,
}
