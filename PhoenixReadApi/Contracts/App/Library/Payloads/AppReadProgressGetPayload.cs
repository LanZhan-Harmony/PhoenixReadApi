using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Library;

internal sealed class AppReadProgressGetPayload
{
    [JsonPropertyName("book_ids")]
    public Dictionary<string, IReadOnlyList<long>> BookIds { get; init; } = [];
}
