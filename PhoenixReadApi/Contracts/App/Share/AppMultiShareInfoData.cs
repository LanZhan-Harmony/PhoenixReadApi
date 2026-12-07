using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Share;

internal sealed class AppMultiShareEntry
{
    [JsonPropertyName("share_url")]
    public string ShareUrl { get; init; } = string.Empty;

    [JsonPropertyName("short_url")]
    public string ShortUrl { get; init; } = string.Empty;
}
