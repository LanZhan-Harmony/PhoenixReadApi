using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>有声听书播放信息（<c>/reading/reader/audio/playinfo/</c>）响应单项。</summary>
internal sealed class AppAudiobookPlayInfoData
{
    [JsonPropertyName("vid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Vid { get; init; } = string.Empty;

    [JsonPropertyName("item_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("quality")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Quality { get; init; }

    [JsonPropertyName("is_encrypt")]
    public bool IsEncrypt { get; init; }

    [JsonPropertyName("encryption_key")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string EncryptionKey { get; init; } = string.Empty;

    [JsonPropertyName("indate")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Indate { get; init; }

    [JsonPropertyName("main_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string MainUrl { get; init; } = string.Empty;

    [JsonPropertyName("backup_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BackupUrl { get; init; } = string.Empty;

    [JsonPropertyName("video_model")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoModel { get; init; } = string.Empty;
}
