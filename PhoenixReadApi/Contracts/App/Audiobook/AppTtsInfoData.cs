using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>章节在线 TTS 音色容器。</summary>
internal sealed class AppTtsInfoData
{
    [JsonPropertyName("tone")]
    public IReadOnlyList<AppTtsToneData> Tone { get; init; } = [];
}
