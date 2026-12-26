namespace PhoenixReadApi;

/// <summary>章节级在线与离线 TTS 音色集合。</summary>
public sealed class AudiobookChapterTones
{
    /// <summary>章节 ID（<c>item_id</c>）。</summary>
    public string ChapterId { get; init; } = string.Empty;

    /// <summary>可用的在线 TTS 音色列表。</summary>
    public IReadOnlyList<AudiobookTone> Tones { get; init; } = [];

    /// <summary>可用的离线 TTS 音色列表。</summary>
    public IReadOnlyList<AudiobookTone> OfflineTones { get; init; } = [];
}
