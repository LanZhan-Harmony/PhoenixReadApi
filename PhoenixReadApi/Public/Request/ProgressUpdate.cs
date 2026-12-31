namespace PhoenixReadApi;

/// <summary>用于细粒度阅读或播放进度同步的条目描述符。</summary>
public sealed class ProgressUpdate
{
    /// <summary>内容类型。</summary>
    public required PhoenixContentType ContentType { get; init; }

    /// <summary>目标作品 ID（小说、漫画、短剧、合集、短视频 ID；有声书真人听书传有声书 ID，AI 智能朗读传原著小说 ID）。</summary>
    public required string TargetId { get; init; }

    /// <summary>章节或话次 ID（小说、漫画或有声书使用；视频类留空）。</summary>
    public string ChapterId { get; init; } = string.Empty;

    /// <summary>分集或视频 ID（短剧分集、合集子视频或短视频使用；书籍与听书留空）。</summary>
    public string VideoId { get; init; } = string.Empty;

    /// <summary>当前播放位置（毫秒；视频类使用，听书上报通常为 0）。</summary>
    public long CurrentPositionMs { get; init; }

    /// <summary>累计播放时长（毫秒）。</summary>
    public long AccumulatedPlayTimeMs { get; init; }

    /// <summary>页码索引（小说使用，从 0 开始）。</summary>
    public int PageIndex { get; init; }

    /// <summary>页内阅读进度比例（0.0 到 1.0）。</summary>
    public float PageProgressRate { get; init; }

    /// <summary>当前章节进度百分比字符串（0～100，如 <c>"26.1334"</c>）。</summary>
    public string? ChapterProgressPercent { get; init; }

    /// <summary>整部作品的总体进度字符串（小说/AI 听书及切集初始化通常为 0～1 比例字符串如 <c>"0.0019"</c>；真人听书播放中可能为 0～100 百分比）。</summary>
    public string? OverallProgressRate { get; init; }

    /// <summary>段落 ID。</summary>
    public string? ParagraphId { get; init; }

    /// <summary>段落内偏移量。</summary>
    public int ParagraphOffset { get; init; }

    /// <summary>精细段落定位信息。</summary>
    public ReadingPosition? Position { get; init; }

    /// <summary>频道 ID。</summary>
    public long ChannelId { get; init; }

    /// <summary>当前频道 ID。</summary>
    public long CurrentChannelId { get; init; }

    /// <summary>体裁类型。</summary>
    public int GenreType { get; init; }

    /// <summary>音色 ID（小说听书等场景使用，默认 0，小说阅读为 -1）。</summary>
    public int ToneId { get; init; }

    /// <summary>最近阅读或播放时间（Unix 毫秒）；为 0 时默认使用当前时间。</summary>
    public long UpdatedAtUnixMilliseconds { get; init; }

    /// <summary>构造小说精细阅读进度上报条目。</summary>
    /// <param name="novelId">小说 ID。</param>
    /// <param name="chapterId">章节 ID。</param>
    /// <param name="pageIndex">章节内页码索引。</param>
    /// <param name="pageProgressRate">页内阅读进度比例。</param>
    /// <param name="chapterProgressPercent">当前章节进度百分比字符串（0～100）。</param>
    /// <param name="overallProgressRate">整部作品总体进度字符串。</param>
    /// <param name="paragraphId">段落 ID。</param>
    /// <param name="paragraphOffset">段落内偏移量。</param>
    /// <param name="position">精细段落定位信息。</param>
    /// <param name="channelId">频道 ID。</param>
    /// <param name="genreType">体裁类型。</param>
    /// <param name="toneId">音色 ID。</param>
    /// <param name="updatedAtUnixMilliseconds">最近阅读时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>小说精细进度上报描述符。</returns>
    public static ProgressUpdate FromNovel(
        string novelId,
        string chapterId,
        int pageIndex = 0,
        float pageProgressRate = 0,
        string? chapterProgressPercent = null,
        string? overallProgressRate = null,
        string paragraphId = "0",
        int paragraphOffset = 0,
        ReadingPosition? position = null,
        long channelId = 0,
        int genreType = 0,
        int toneId = -1,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.Book,
            TargetId = novelId,
            ChapterId = chapterId,
            PageIndex = Math.Max(0, pageIndex),
            PageProgressRate = pageProgressRate,
            ChapterProgressPercent = chapterProgressPercent,
            OverallProgressRate = overallProgressRate,
            ParagraphId = paragraphId,
            ParagraphOffset = Math.Max(0, paragraphOffset),
            Position = position,
            ChannelId = channelId,
            GenreType = genreType,
            ToneId = toneId,
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造漫画精细阅读进度上报条目。</summary>
    /// <param name="comicId">漫画 ID。</param>
    /// <param name="chapterId">话次 ID。</param>
    /// <param name="pageIndex">话次内页码索引。</param>
    /// <param name="pageProgressRate">页内阅读进度比例。</param>
    /// <param name="chapterProgressPercent">当前话次进度百分比字符串（0～100）。</param>
    /// <param name="overallProgressRate">整部作品总体进度字符串。</param>
    /// <param name="paragraphId">段落 ID（漫画通常为 <c>"-1"</c>）。</param>
    /// <param name="paragraphOffset">段落内偏移量。</param>
    /// <param name="position">精细段落定位信息。</param>
    /// <param name="channelId">频道 ID。</param>
    /// <param name="toneId">音色 ID。</param>
    /// <param name="updatedAtUnixMilliseconds">最近阅读时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>漫画精细进度上报描述符。</returns>
    public static ProgressUpdate FromComic(
        string comicId,
        string chapterId,
        int pageIndex = 0,
        float pageProgressRate = 0,
        string? chapterProgressPercent = null,
        string? overallProgressRate = null,
        string paragraphId = "-1",
        int paragraphOffset = 0,
        ReadingPosition? position = null,
        long channelId = 0,
        int toneId = -1,
        long updatedAtUnixMilliseconds = 0
    ) =>
        FromNovel(
            comicId,
            chapterId,
            pageIndex,
            pageProgressRate,
            chapterProgressPercent,
            overallProgressRate,
            paragraphId,
            paragraphOffset,
            position,
            channelId,
            genreType: 0,
            toneId,
            updatedAtUnixMilliseconds
        );

    /// <summary>构造有声书精细播放进度上报条目。</summary>
    /// <param name="audiobookId">真人听书传入有声书 ID，AI 智能朗读传入原著小说 ID。</param>
    /// <param name="chapterId">音频章节 ID。</param>
    /// <param name="currentPositionMs">当前播放位置（毫秒；听书上报通常为 0，实际进度通过比例字段同步）。</param>
    /// <param name="chapterProgressPercent">当前章节进度百分比字符串（0～100）。</param>
    /// <param name="overallProgressRate">整部作品总体进度字符串。</param>
    /// <param name="channelId">频道 ID。</param>
    /// <param name="genreType">体裁类型。</param>
    /// <param name="toneId">音色 ID（真人听书播放中为 -1、初始化为 0；AI 智能朗读为正整数音色 ID）。</param>
    /// <param name="updatedAtUnixMilliseconds">最近收听时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>有声书精细进度上报描述符。</returns>
    public static ProgressUpdate FromAudiobook(
        string audiobookId,
        string chapterId,
        long currentPositionMs = 0,
        string? chapterProgressPercent = null,
        string? overallProgressRate = null,
        long channelId = 0,
        int genreType = 0,
        int toneId = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.Audiobook,
            TargetId = audiobookId,
            ChapterId = chapterId,
            CurrentPositionMs = Math.Max(0, currentPositionMs),
            ChapterProgressPercent = chapterProgressPercent ?? "0",
            OverallProgressRate = overallProgressRate ?? "0",
            ParagraphId = "-1",
            Position = new ReadingPosition
            {
                StartContainerIndex = -1,
                StartElementIndex = -1,
                StartElementOffset = -1,
            },
            ChannelId = channelId,
            GenreType = genreType,
            ToneId = toneId,
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造短剧精细播放进度上报条目。</summary>
    /// <param name="dramaId">短剧 ID。</param>
    /// <param name="videoId">分集视频 ID。</param>
    /// <param name="currentPositionMs">当前播放位置（毫秒）。</param>
    /// <param name="accumulatedPlayTimeMs">累计播放时长（毫秒）。</param>
    /// <param name="updatedAtUnixMilliseconds">最近观看时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>短剧精细进度上报描述符。</returns>
    public static ProgressUpdate FromDrama(
        string dramaId,
        string videoId,
        long currentPositionMs = 0,
        long accumulatedPlayTimeMs = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.Drama,
            TargetId = dramaId,
            VideoId = videoId,
            CurrentPositionMs = Math.Max(0, currentPositionMs),
            AccumulatedPlayTimeMs = Math.Max(0, accumulatedPlayTimeMs),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造视频合集精细播放进度上报条目。</summary>
    /// <param name="albumId">合集 ID。</param>
    /// <param name="videoId">子视频 ID。</param>
    /// <param name="currentPositionMs">当前播放位置（毫秒）。</param>
    /// <param name="accumulatedPlayTimeMs">累计播放时长（毫秒）。</param>
    /// <param name="updatedAtUnixMilliseconds">最近观看时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>合集精细进度上报描述符。</returns>
    public static ProgressUpdate FromVideoAlbum(
        string albumId,
        string videoId,
        long currentPositionMs = 0,
        long accumulatedPlayTimeMs = 0,
        long updatedAtUnixMilliseconds = 0
    ) =>
        new()
        {
            ContentType = PhoenixContentType.VideoAlbum,
            TargetId = albumId,
            VideoId = videoId,
            CurrentPositionMs = Math.Max(0, currentPositionMs),
            AccumulatedPlayTimeMs = Math.Max(0, accumulatedPlayTimeMs),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };

    /// <summary>构造独立短视频精细播放进度上报条目。</summary>
    /// <param name="videoId">短视频 ID。</param>
    /// <param name="currentPositionMs">当前播放位置（毫秒）。</param>
    /// <param name="accumulatedPlayTimeMs">累计播放时长（毫秒）。</param>
    /// <param name="updatedAtUnixMilliseconds">最近观看时间（Unix 毫秒）；0 表示当前时间。</param>
    /// <returns>短视频精细进度上报描述符。</returns>
    public static ProgressUpdate FromShortVideo(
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
            CurrentPositionMs = Math.Max(0, currentPositionMs),
            AccumulatedPlayTimeMs = Math.Max(0, accumulatedPlayTimeMs),
            UpdatedAtUnixMilliseconds = Math.Max(0, updatedAtUnixMilliseconds),
        };
}
