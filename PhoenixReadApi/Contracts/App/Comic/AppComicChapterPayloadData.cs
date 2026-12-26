using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Comic;

/// <summary>解密并解压后的漫画话次 JSON 载荷。</summary>
internal sealed class AppComicChapterPayloadData
{
    [JsonPropertyName("itemId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("encrypt")]
    public bool Encrypt { get; init; }

    [JsonPropertyName("encrypt_key")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string EncryptKey { get; init; } = string.Empty;

    [JsonPropertyName("picInfos")]
    public IReadOnlyList<AppComicImageData> PicInfos { get; init; } = [];

    [JsonPropertyName("lowPicInfos")]
    public IReadOnlyList<AppComicImageData> LowPicInfos { get; init; } = [];
}
