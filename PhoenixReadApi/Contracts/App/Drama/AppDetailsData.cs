using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;

namespace PhoenixReadApi.Internal.Contracts.App.Drama;

internal sealed class AppDetailsData
{
    [JsonPropertyName("video_data")]
    public DramaDto VideoData { get; init; } = new();

    [JsonPropertyName("video_relate_book")]
    public DramaRelateBookContainerDto RelateBook { get; init; } = new();
}
