using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;

namespace PhoenixReadApi.Internal.Contracts.App.Drama;

internal sealed class AppMultiVideoDetailEntry
{
    [JsonPropertyName("video_data")]
    public DramaDto? VideoData { get; init; }
}
