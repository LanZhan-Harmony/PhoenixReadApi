using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Comic;

/// <summary>解密后的漫画话次 JSON 中的单张图片条目。</summary>
internal sealed class AppComicImageData
{
    [JsonPropertyName("picUrl")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string PicUrl { get; init; } = string.Empty;

    [JsonPropertyName("width")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Width { get; init; }

    [JsonPropertyName("height")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Height { get; init; }

    [JsonPropertyName("md5")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Md5 { get; init; } = string.Empty;
}
