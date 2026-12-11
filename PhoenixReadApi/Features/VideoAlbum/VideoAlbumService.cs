using System.Globalization;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Drama;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.VideoAlbum;

using ShortVideoModel = PhoenixReadApi.ShortVideo;
using VideoAlbumModel = PhoenixReadApi.VideoAlbum;

/// <summary>视频合集详情与批量详情业务服务。</summary>
internal sealed class VideoAlbumService : PhoenixFeatureService
{
    internal VideoAlbumService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<VideoAlbumDetails> GetDetailsAsync(
        string albumId,
        CancellationToken cancellationToken
    )
    {
        AppAlbumModel model = await FetchAlbumModelAsync(_appTransport, albumId, cancellationToken)
            .ConfigureAwait(false);

        List<ShortVideoModel> videos = [];
        foreach (AppAlbumSeasonItemDto item in model.EffectiveItems)
        {
            string sid = item.EffectiveSeriesId;
            if (string.IsNullOrWhiteSpace(sid))
            {
                continue;
            }

            string videoId = !string.IsNullOrWhiteSpace(item.VideoId) ? item.VideoId : sid;
            videos.Add(
                new ShortVideoModel
                {
                    Id = sid,
                    VideoId = videoId,
                    Title = item.Title,
                    Description = item.Intro,
                    CoverUrl = item.Cover,
                    Duration = TimeSpan.FromSeconds(Math.Max(0, item.Duration)),
                    IsAiGenerated =
                        item.AiUsageType > 0 || !string.IsNullOrWhiteSpace(item.AiLogoImageUrl),
                }
            );
        }

        string resolvedId = !string.IsNullOrWhiteSpace(model.EffectiveId)
            ? model.EffectiveId
            : albumId.Trim();
        int count =
            model.EpisodeCount > 0 ? model.EpisodeCount
            : model.SeasonCount > 0 ? model.SeasonCount
            : videos.Count;

        return new VideoAlbumDetails
        {
            Album = new VideoAlbumModel
            {
                Id = resolvedId,
                Title = model.EffectiveTitle,
                Description = model.EffectiveIntro,
                CoverUrl = model.EffectiveCover,
                VideoCount = count,
                PlayCount = Math.Max(0, model.PlayCount),
                Heat = ValueNormalizer.Heat(model.HotScoreText),
                LikeCount = Math.Max(0, model.DiggCount),
                FavoriteCount = Math.Max(0, model.FollowedCount),
                Author = DramaMapper.MapUgcUser(model.UgcUserInfo),
                Status = DramaMapper.ReleaseStatusFromValue(model.SeriesStatus),
                CreatedAtUnixSeconds = Math.Max(0, model.CreateTime),
                IsAiGenerated =
                    model.AiUsageType > 0
                    || !string.IsNullOrWhiteSpace(model.AiLogoImageUrl)
                    || videos.Any(static v => v.IsAiGenerated),
            },
            Videos = videos,
        };
    }

    internal Task<IReadOnlyList<VideoAlbumModel>> GetBatchDetailsAsync(
        IEnumerable<string> albumIds,
        CancellationToken cancellationToken
    ) =>
        MultiVideoDetailClient.FetchAsync(
            _appTransport,
            albumIds,
            nameof(albumIds),
            "合集 ID",
            MapBatchVideoAlbum,
            cancellationToken
        );

    internal static async Task<AppAlbumModel> FetchAlbumModelAsync(
        PhoenixReadAppTransport appTransport,
        string albumId,
        CancellationToken cancellationToken
    )
    {
        albumId = (albumId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(albumId))
        {
            throw new ArgumentException("合集 ID 不能为空。", nameof(albumId));
        }

        AppAlbumPayload payload = new() { AlbumId = albumId, NeedVideoDetailInfo = true };

        AppResponse<AppAlbumData> response = await appTransport
            .PostAsync<AppAlbumPayload, AppAlbumData>(
                "/novel/player/album_detail/v1/",
                payload,
                commentRequest: false,
                cancellationToken
            )
            .ConfigureAwait(false);

        AppAlbumModel? model = response.Data?.AlbumData;
        if (
            model is null
            || (string.IsNullOrWhiteSpace(model.EffectiveId) && model.EffectiveItems.Count == 0)
        )
        {
            throw new PhoenixReadApiResponseException("合集信息不存在或暂不可用。", "album");
        }

        return model;
    }

    private static VideoAlbumModel MapBatchVideoAlbum(string fallbackId, DramaDto dto)
    {
        string id = ValueNormalizer.First(dto.SeriesId, dto.SeriesIdNumber, fallbackId);
        long createdAt = long.TryParse(
            dto.CreateTime,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out long parsedCreatedAt
        )
            ? parsedCreatedAt
            : 0;
        long playCount = ValueNormalizer.Heat(
            ValueNormalizer.First(dto.SeriesPlayCount, dto.PlayCount)
        );
        long heat = ValueNormalizer.Heat(dto.HotScore);
        string status = ValueNormalizer.First(dto.SeriesStatus, dto.Status);

        return new VideoAlbumModel
        {
            Id = id,
            Title = ValueNormalizer.First(dto.SeriesTitle, dto.Title, dto.SeriesName, id),
            Description = ValueNormalizer.First(dto.SeriesIntro, dto.VideoDescription, dto.Intro),
            CoverUrl = DramaMapper.ResolveCover(dto),
            VideoCount = Math.Max(0, dto.EpisodeCount),
            PlayCount = Math.Max(0, playCount),
            Heat = Math.Max(0, heat),
            LikeCount = Math.Max(0, dto.DiggCount),
            FavoriteCount = Math.Max(0, dto.FollowedCount),
            Status = DramaMapper.ReleaseStatusFromValue(status),
            CreatedAtUnixSeconds = Math.Max(0, createdAt),
            IsAiGenerated = dto.AiUsageType > 0 || !string.IsNullOrWhiteSpace(dto.AiLogoImageUrl),
        };
    }
}
