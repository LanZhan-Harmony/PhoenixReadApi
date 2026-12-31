using System.Globalization;
using System.Text.Json;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Audiobook;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Crypto;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Audiobook;

/// <summary>有声听书播放地址解析、CENC 密钥解码、原文高亮时间轴与音色字典服务。</summary>
internal sealed class AudiobookService : PhoenixFeatureService
{
    private const int MaxPlayInfoBatchSize = 20;
    private const int MaxToneBatchSize = 50;
    private const int TitleParagraphSentinel = 10000;
    private const string PlayInfoPath = "/reading/reader/audio/playinfo/";
    private const string TimepointPath = "/reading/reader/audio/timepoint/";
    private const string ChapterInfosPath = "/reading/bookapi/directory/all_infos/v";

    internal AudiobookService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<AudiobookMedia> ResolveMediaAsync(
        string audiobookId,
        string chapterId,
        int toneId,
        CancellationToken cancellationToken
    )
    {
        audiobookId = NormalizeNumericId(
            audiobookId,
            nameof(audiobookId),
            "作品 ID 必须为纯数字。"
        );
        chapterId = NormalizeNumericId(chapterId, nameof(chapterId), "章节 ID 必须为纯数字。");
        ValidateToneId(toneId);

        IReadOnlyList<AppAudiobookPlayInfoData> items = await FetchPlayInfoRawAsync(
                audiobookId,
                [chapterId],
                toneId,
                cancellationToken
            )
            .ConfigureAwait(false);

        AppAudiobookPlayInfoData? match = items.FirstOrDefault(item =>
            string.Equals(item.ItemId, chapterId, StringComparison.Ordinal)
        ) ?? items.FirstOrDefault();

        if (match is null)
        {
            throw new PhoenixReadApiResponseException(
                "未找到指定章节的有声听书播放信息。",
                PlayInfoPath
            );
        }

        AudiobookMedia media = MapMedia(audiobookId, chapterId, toneId, match);
        if (string.IsNullOrWhiteSpace(media.Url) && string.IsNullOrWhiteSpace(media.BackupUrl))
        {
            throw new PhoenixReadApiResponseException(
                "服务端未返回有效的音频播放地址。",
                PlayInfoPath
            );
        }

        return media;
    }

    internal async Task<IReadOnlyList<AudiobookMedia>> ResolveBatchMediaAsync(
        string audiobookId,
        IEnumerable<string> chapterIds,
        int toneId,
        CancellationToken cancellationToken
    )
    {
        audiobookId = NormalizeNumericId(
            audiobookId,
            nameof(audiobookId),
            "作品 ID 必须为纯数字。"
        );
        ArgumentNullException.ThrowIfNull(chapterIds);
        ValidateToneId(toneId);

        List<string> normalizedIds = NormalizeDistinctIds(
            chapterIds,
            nameof(chapterIds),
            "章节 ID 必须为纯数字。"
        );
        if (normalizedIds.Count == 0)
        {
            return [];
        }

        List<AudiobookMedia> results = new(normalizedIds.Count);
        for (int i = 0; i < normalizedIds.Count; i += MaxPlayInfoBatchSize)
        {
            List<string> batch = normalizedIds.GetRange(
                i,
                Math.Min(MaxPlayInfoBatchSize, normalizedIds.Count - i)
            );
            IReadOnlyList<AppAudiobookPlayInfoData> items = await FetchPlayInfoRawAsync(
                    audiobookId,
                    batch,
                    toneId,
                    cancellationToken
                )
                .ConfigureAwait(false);

            Dictionary<string, AppAudiobookPlayInfoData> byId = new(StringComparer.Ordinal);
            foreach (AppAudiobookPlayInfoData item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.ItemId))
                {
                    byId.TryAdd(item.ItemId.Trim(), item);
                }
            }

            foreach (string id in batch)
            {
                if (!byId.TryGetValue(id, out AppAudiobookPlayInfoData? item))
                {
                    continue;
                }

                AudiobookMedia media = MapMedia(audiobookId, id, toneId, item);
                if (
                    string.IsNullOrWhiteSpace(media.Url)
                    && string.IsNullOrWhiteSpace(media.BackupUrl)
                )
                {
                    continue;
                }

                results.Add(media);
            }
        }

        return results;
    }

    internal async Task<IReadOnlyList<AudiobookTimepoint>> GetTimepointsAsync(
        string audiobookId,
        string chapterId,
        int toneId,
        CancellationToken cancellationToken
    )
    {
        audiobookId = NormalizeNumericId(
            audiobookId,
            nameof(audiobookId),
            "作品 ID 必须为纯数字。"
        );
        chapterId = NormalizeNumericId(chapterId, nameof(chapterId), "章节 ID 必须为纯数字。");
        ValidateToneId(toneId);

        string requestType = toneId > 0 ? "1" : "3";
        AppResponse<AppAudiobookTimepointData> response = await _appTransport
            .GetAsync<AppAudiobookTimepointData>(
                TimepointPath,
                [
                    new("tone_id", toneId.ToString(CultureInfo.InvariantCulture)),
                    new("book_id", audiobookId),
                    new("item_id", chapterId),
                    new("req_type", requestType),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);

        IReadOnlyList<AppAudiobookTimepointItemData>? points = response.Data?.TimePoints;
        if (points is null || points.Count == 0)
        {
            return [];
        }

        List<AudiobookTimepoint> results = new(points.Count);
        foreach (AppAudiobookTimepointItemData item in points)
        {
            results.Add(
                new AudiobookTimepoint
                {
                    StartOffsetMs = Math.Max(0, item.StartTime),
                    EndOffsetMs = Math.Max(0, item.EndTime),
                    IsTitle = item.IsTitle || item.StartParagraph == TitleParagraphSentinel,
                    StartParagraphIndex = item.StartParagraph,
                    StartParagraphOffset = Math.Max(0, item.StartParagraphOffset),
                    EndParagraphIndex = item.EndParagraph,
                    EndParagraphOffset = Math.Max(0, item.EndParagraphOffset),
                }
            );
        }

        return results;
    }

    internal async Task<IReadOnlyList<AudiobookChapterTones>> GetBatchTonesAsync(
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(chapterIds);
        List<string> normalizedIds = NormalizeDistinctIds(
            chapterIds,
            nameof(chapterIds),
            "章节 ID 必须为纯数字。"
        );
        if (normalizedIds.Count == 0)
        {
            return [];
        }

        List<AudiobookChapterTones> results = new(normalizedIds.Count);
        for (int i = 0; i < normalizedIds.Count; i += MaxToneBatchSize)
        {
            List<string> batch = normalizedIds.GetRange(
                i,
                Math.Min(MaxToneBatchSize, normalizedIds.Count - i)
            );
            AppResponse<IReadOnlyList<AppChapterToneInfoData>> response = await _appTransport
                .GetAsync<IReadOnlyList<AppChapterToneInfoData>>(
                    ChapterInfosPath,
                    [
                        new("item_ids", string.Join(",", batch)),
                        new("with_virtual_directory", "false"),
                        new("with_chapter_abstract", "false"),
                        new("without_tone_infos", "false"),
                        new("ug_lock_mode", "0"),
                        new("directory_source", "1"),
                    ],
                    cancellationToken
                )
                .ConfigureAwait(false);

            Dictionary<string, AppChapterToneInfoData> byId = new(StringComparer.Ordinal);
            foreach (AppChapterToneInfoData item in response.Data ?? [])
            {
                if (!string.IsNullOrWhiteSpace(item.ItemId))
                {
                    byId.TryAdd(item.ItemId.Trim(), item);
                }
            }

            foreach (string id in batch)
            {
                if (!byId.TryGetValue(id, out AppChapterToneInfoData? item))
                {
                    continue;
                }

                results.Add(
                    new AudiobookChapterTones
                    {
                        ChapterId = id,
                        Tones = MapTones(item.TtsInfo?.Tone ?? [], isOffline: false),
                        OfflineTones = MapTones(item.OfflineTtsTones, isOffline: true),
                    }
                );
            }
        }

        return results;
    }

    private async Task<IReadOnlyList<AppAudiobookPlayInfoData>> FetchPlayInfoRawAsync(
        string audiobookId,
        IReadOnlyList<string> chapterIds,
        int toneId,
        CancellationToken cancellationToken
    )
    {
        AppResponse<IReadOnlyList<AppAudiobookPlayInfoData>> response = await _appTransport
            .GetAsync<IReadOnlyList<AppAudiobookPlayInfoData>>(
                PlayInfoPath,
                [
                    new("item_ids", string.Join(",", chapterIds)),
                    new("tone_id", toneId.ToString(CultureInfo.InvariantCulture)),
                    new("book_id", audiobookId),
                    new("req_type", "0"),
                    new("is_local_book", "false"),
                    new("preload_offset", "0"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);

        return response.Data ?? [];
    }

    private static AudiobookMedia MapMedia(
        string audiobookId,
        string chapterId,
        int toneId,
        AppAudiobookPlayInfoData item
    )
    {
        AppAudiobookVideoModelData? videoModel = TryDeserializeVideoModel(item.VideoModel);
        AppAudiobookVideoItemData? firstStream =
            videoModel?.VideoList.Count > 0 ? videoModel.VideoList[0] : null;
        AppAudiobookVideoMetaData? meta = firstStream?.VideoMeta;
        AppAudiobookEncryptInfoData? encryptInfo = firstStream?.EncryptInfo;

        bool isEncrypted = item.IsEncrypt || (encryptInfo?.Encrypt ?? false);
        string spadeA = ValueNormalizer.First(encryptInfo?.SpadeA, item.EncryptionKey);
        string decryptionKey = string.Empty;
        if (isEncrypted && !string.IsNullOrWhiteSpace(spadeA))
        {
            byte[] keyBytes = ContentKeyDecoder.Decode(spadeA);
            decryptionKey = Convert.ToHexStringLower(keyBytes);
        }

        double durationSeconds = videoModel?.VideoDuration ?? 0;
        TimeSpan duration =
            durationSeconds > 0 && double.IsFinite(durationSeconds)
                ? TimeSpan.FromSeconds(durationSeconds)
                : TimeSpan.Zero;

        long expiresAt = Math.Max(
            0,
            videoModel?.UrlExpire > 0 ? videoModel.UrlExpire : item.Indate
        );
        long bitrate = meta?.RealBitrate > 0 ? meta.RealBitrate : (meta?.Bitrate ?? 0);

        return new AudiobookMedia
        {
            AudiobookId = audiobookId,
            ChapterId = ValueNormalizer.First(item.ItemId, chapterId),
            ToneId = toneId,
            AudioResourceId = ValueNormalizer.First(videoModel?.VideoId, item.Vid),
            Url = ValueNormalizer.First(firstStream?.MainUrl, item.MainUrl),
            BackupUrl = ValueNormalizer.First(firstStream?.BackupUrl, item.BackupUrl),
            Duration = duration,
            Quality = Math.Max(0, item.Quality),
            Container = ParseContainer(meta?.ContainerType),
            Codec = ParseCodec(meta?.CodecType),
            SampleRate = Math.Max(0, meta?.AudioSampleRate ?? 0),
            Bitrate = Math.Max(0, bitrate),
            Size = Math.Max(0, meta?.Size ?? 0),
            IsEncrypted = isEncrypted,
            EncryptionMethod = encryptInfo?.EncryptionMethod ?? string.Empty,
            KeyId = encryptInfo?.KeyId ?? string.Empty,
            DecryptionKey = decryptionKey,
            ExpiresAtUnixSeconds = expiresAt,
        };
    }

    private static AppAudiobookVideoModelData? TryDeserializeVideoModel(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonAotSerializer.Deserialize<AppAudiobookVideoModelData>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<AudiobookTone> MapTones(
        IReadOnlyList<AppTtsToneData> items,
        bool isOffline
    )
    {
        if (items.Count == 0)
        {
            return [];
        }

        List<AudiobookTone> tones = new(items.Count);
        foreach (AppTtsToneData item in items)
        {
            tones.Add(
                new AudiobookTone
                {
                    Id = item.Id,
                    Name = item.Title,
                    ParentToneId = item.ParentToneId,
                    Gender = item.ToneGender switch
                    {
                        1 => ToneGender.Male,
                        2 => ToneGender.Female,
                        _ => ToneGender.Unknown,
                    },
                    Duration = TimeSpan.FromMilliseconds(Math.Max(0, item.Duration)),
                    IconUrl = item.IconUrl,
                    IsOffline = isOffline,
                }
            );
        }

        return tones;
    }

    private static AudioContainer ParseContainer(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "m4a" => AudioContainer.M4a,
            "mp4" => AudioContainer.Mp4,
            _ => AudioContainer.Unknown,
        };

    private static AudioCodec ParseCodec(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "aac" => AudioCodec.Aac,
            "opus" => AudioCodec.Opus,
            _ => AudioCodec.Unknown,
        };

    private static void ValidateToneId(int toneId)
    {
        if (toneId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(toneId), "音色 ID 不能为负数。");
        }
    }

    private static List<string> NormalizeDistinctIds(
        IEnumerable<string> rawIds,
        string paramName,
        string errorMessage
    )
    {
        List<string> normalizedIds = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (string? raw in rawIds)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string id = NormalizeNumericId(raw, paramName, errorMessage);
            if (seen.Add(id))
            {
                normalizedIds.Add(id);
            }
        }

        return normalizedIds;
    }

    private static string NormalizeNumericId(string value, string paramName, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        string trimmed = value.Trim();
        return ValueNormalizer.IsNumericId(trimmed)
            ? trimmed
            : throw new ArgumentException(message, paramName);
    }
}
