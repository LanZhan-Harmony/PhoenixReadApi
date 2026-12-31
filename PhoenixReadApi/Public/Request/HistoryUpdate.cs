namespace PhoenixReadApi;

/// <summary>用于粗粒度历史记录上报的条目描述符（支持混合多种类型）。</summary>
public sealed class HistoryUpdate
{
    /// <summary>历史记录类型。</summary>
    public required PhoenixContentType ContentType { get; init; }

    /// <summary>目标内容 ID（小说/漫画/短剧/合集/短视频/图文 ID；有声听书传原著小说 ID）。</summary>
    public required string TargetId { get; init; }

    /// <summary>关联视频 ID（短剧分集、合集子视频或短视频需要；小说/漫画/有声书/图文可留空）。</summary>
    public string VideoId { get; init; } = string.Empty;

    /// <summary>有声书专用的真人有声书 ID（真人听书必填；AI 智能朗读留空）。</summary>
    public string AudiobookId { get; init; } = string.Empty;

    /// <summary>AI 智能朗读音色 ID（真人听书为 0；AI 朗读为正整数音色 ID）。</summary>
    public int ToneId { get; init; }

    /// <summary>从 1 开始的集数或子视频序号。</summary>
    public int EpisodeNumber { get; init; }

    /// <summary>从 0 开始的章节序号（小说、漫画或有声书使用）。</summary>
    public int ChapterIndex { get; init; }

    /// <summary>当前播放位置（毫秒）。</summary>
    public long CurrentPositionMs { get; init; }

    /// <summary>累计播放时长（毫秒）；未提供时客户端使用当前播放位置。</summary>
    public long AccumulatedPlayTimeMs { get; init; }

    /// <summary>最近阅读或观看时间（Unix 毫秒）；为 0 时默认使用当前时间。</summary>
    public long UpdatedAtUnixMilliseconds { get; init; }

    /// <summary>构造短剧历史记录上报条目。</summary>
    /// <param name="dramaId">短剧 ID。</param>
    /// <param name="videoId">分集视频 ID。</param>
    /// <param name="episodeNumber">从 1 开始的分集序号。</param>
    /// <param name="currentPositionMs">当前播放位置（毫秒）。</param>
    /// <param name="accumulatedPlayTimeMs">累计播放时长（毫秒）。</param>
    /// <param name="updatedAtUnixMilliseconds">最近观看时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>短剧历史记录上报描述符。</returns>
    public static HistoryUpdate FromDrama(
        string dramaId,
        string videoId,
        int episodeNumber = 1,
        long currentPositionMs = 0,
        long accumulatedPlayTimeMs = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.Drama,
            TargetId = dramaId,
            VideoId = videoId,
            EpisodeNumber = episodeNumber > 0 ? episodeNumber : 1,
            CurrentPositionMs = Math.Max(0, currentPositionMs),
            AccumulatedPlayTimeMs = Math.Max(0, accumulatedPlayTimeMs),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造视频合集历史记录上报条目。</summary>
    /// <param name="albumId">合集 ID。</param>
    /// <param name="videoId">子视频 ID。</param>
    /// <param name="episodeNumber">从 1 开始的子视频序号。</param>
    /// <param name="currentPositionMs">当前播放位置（毫秒）。</param>
    /// <param name="accumulatedPlayTimeMs">累计播放时长（毫秒）。</param>
    /// <param name="updatedAtUnixMilliseconds">最近观看时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>合集历史记录上报描述符。</returns>
    public static HistoryUpdate FromVideoAlbum(
        string albumId,
        string videoId,
        int episodeNumber = 1,
        long currentPositionMs = 0,
        long accumulatedPlayTimeMs = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.VideoAlbum,
            TargetId = albumId,
            VideoId = videoId,
            EpisodeNumber = episodeNumber > 0 ? episodeNumber : 1,
            CurrentPositionMs = Math.Max(0, currentPositionMs),
            AccumulatedPlayTimeMs = Math.Max(0, accumulatedPlayTimeMs),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造独立短视频历史记录上报条目。</summary>
    /// <param name="videoId">短视频 ID。</param>
    /// <param name="currentPositionMs">当前播放位置（毫秒）。</param>
    /// <param name="accumulatedPlayTimeMs">累计播放时长（毫秒）。</param>
    /// <param name="updatedAtUnixMilliseconds">最近观看时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>短视频历史记录上报描述符。</returns>
    public static HistoryUpdate FromShortVideo(
        string videoId,
        long currentPositionMs = 0,
        long accumulatedPlayTimeMs = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.ShortVideo,
            TargetId = videoId,
            VideoId = videoId,
            EpisodeNumber = 1,
            CurrentPositionMs = Math.Max(0, currentPositionMs),
            AccumulatedPlayTimeMs = Math.Max(0, accumulatedPlayTimeMs),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造图文帖子浏览历史记录上报条目。</summary>
    /// <param name="postId">图文帖子 ID。</param>
    /// <param name="updatedAtUnixMilliseconds">最近浏览时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>图文帖子历史记录上报描述符。</returns>
    public static HistoryUpdate FromPost(string postId, long updatedAtUnixMilliseconds = 0) =>
        new()
        {
            ContentType = PhoenixContentType.Post,
            TargetId = postId,
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造小说阅读历史记录上报条目。</summary>
    /// <param name="novelId">小说 ID。</param>
    /// <param name="chapterIndex">从 0 开始的章节序号。</param>
    /// <param name="updatedAtUnixMilliseconds">最近阅读时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>小说阅读历史记录上报描述符。</returns>
    public static HistoryUpdate FromNovel(
        string novelId,
        int chapterIndex = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.Book,
            TargetId = novelId,
            ChapterIndex = Math.Max(0, chapterIndex),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造漫画阅读历史记录上报条目。</summary>
    /// <param name="comicId">漫画 ID。</param>
    /// <param name="chapterIndex">从 0 开始的章节序号。</param>
    /// <param name="updatedAtUnixMilliseconds">最近阅读时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>漫画阅读历史记录上报描述符。</returns>
    public static HistoryUpdate FromComic(
        string comicId,
        int chapterIndex = 0,
        long updatedAtUnixMilliseconds = 0
    ) => FromNovel(comicId, chapterIndex, updatedAtUnixMilliseconds);

    /// <summary>构造有声听书历史记录上报条目（支持真人听书与 AI 智能朗读）。</summary>
    /// <param name="novelId">原著小说 ID。</param>
    /// <param name="audiobookId">真人听书的有声书 ID；AI 智能朗读可传 <see langword="null"/> 或空字符串。</param>
    /// <param name="chapterIndex">从 0 开始的章节序号。</param>
    /// <param name="toneId">AI 智能朗读音色 ID；真人听书为 0。</param>
    /// <param name="updatedAtUnixMilliseconds">最近收听时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>有声书历史记录上报描述符。</returns>
    public static HistoryUpdate FromAudiobook(
        string novelId,
        string? audiobookId = null,
        int chapterIndex = 0,
        int toneId = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.Audiobook,
            TargetId = novelId,
            AudiobookId = audiobookId ?? string.Empty,
            ChapterIndex = Math.Max(0, chapterIndex),
            ToneId = Math.Max(0, toneId),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };
}
