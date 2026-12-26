using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>有声听书 <c>video_model.video_list[]</c> 单项。</summary>
internal sealed class AppAudiobookVideoItemData
{
    [JsonPropertyName("main_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string MainUrl { get; init; } = string.Empty;

    [JsonPropertyName("backup_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BackupUrl { get; init; } = string.Empty;

    [JsonPropertyName("video_meta")]
    public AppAudiobookVideoMetaData? VideoMeta { get; init; }

    [JsonPropertyName("encrypt_info")]
    public AppAudiobookEncryptInfoData? EncryptInfo { get; init; }
}
