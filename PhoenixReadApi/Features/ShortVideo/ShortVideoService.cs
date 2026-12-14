using System.Globalization;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Circle;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Features.Circle;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.ShortVideo;

using Drama = PhoenixReadApi.Drama;
using ShortVideoModel = PhoenixReadApi.ShortVideo;
using User = PhoenixReadApi.User;

/// <summary>短视频详情与批量详情业务服务。</summary>
internal sealed class ShortVideoService : PhoenixFeatureService
{
    internal ShortVideoService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<ShortVideoModel> GetDetailsAsync(
        string videoId,
        CancellationToken cancellationToken
    )
    {
        videoId = NormalizeNumericId(videoId, nameof(videoId));

        AppCircleVideoDetailPayload payload = new()
        {
            SeriesId = videoId,
            BizParam = new AppCircleVideoBizParam
            {
                DetailPageVersion = 1,
                DisableDiggStat = false,
                DisableVideoRelateBook = false,
                Source = 5,
                VideoIdType = 1,
            },
        };

        AppResponse<AppCircleVideoDetailData> response = await _appTransport
            .PostAsync<AppCircleVideoDetailPayload, AppCircleVideoDetailData>(
                "/novel/player/video_detail/v1/",
                payload,
                commentRequest: false,
                cancellationToken
            )
            .ConfigureAwait(false);

        AppCircleVideoDetailDataContainer container = response.Data?.VideoData
            ?? throw new PhoenixReadApiResponseException("未找到指定的短视频内容。", "short-video");

        AppCircleVideoSubDetail? subDetail = container.VideoDetailList.FirstOrDefault();
        string resolvedId = ValueNormalizer.First(container.SeriesId, videoId);
        List<Drama> relatedDramas = [];
        foreach (AppCircleVideoSubDetail subDetailItem in container.VideoDetailList)
        {
            if (string.IsNullOrWhiteSpace(subDetailItem.SeriesId))
            {
                continue;
            }

            ReleaseStatus status =
                subDetailItem.EpisodeCount == 0
                && (subDetailItem.OnlineTime > 0 || subDetailItem.OnlineSubscribed.HasValue)
                    ? ReleaseStatus.Upcoming
                    : DramaMapper.ReleaseStatusFromValue(
                        ValueNormalizer.First(subDetailItem.SeriesStatus, subDetailItem.Status)
                    );

            relatedDramas.Add(
                new Drama
                {
                    Id = subDetailItem.SeriesId,
                    Title = subDetailItem.Title,
                    CoverUrl = subDetailItem.CoverUrl,
                    Description = subDetailItem.Introduction,
                    EpisodeCount = Math.Max(0, subDetailItem.EpisodeCount),
                    Status = status,
                    IsAiGenerated =
                        subDetailItem.AiUsageType > 0
                        || !string.IsNullOrWhiteSpace(subDetailItem.AiLogoImageUrl),
                }
            );
        }

        return new ShortVideoModel
        {
            Id = resolvedId,
            Title = ValueNormalizer.First(container.Title, subDetail?.Title, string.Empty),
            Description = ValueNormalizer.First(
                container.Introduction,
                subDetail?.Introduction,
                string.Empty
            ),
            CoverUrl = ValueNormalizer.First(container.CoverUrl, subDetail?.CoverUrl, string.Empty),
            Duration = TimeSpan.FromSeconds(Math.Max(0, container.DurationSeconds)),
            PlayCount = Math.Max(0, Math.Max(container.PlayCount, subDetail?.PlayCount ?? 0)),
            LikeCount = Math.Max(0, container.LikeCount),
            FavoriteCount = Math.Max(0, container.FollowedCount),
            IsLiked = container.HasDigg,
            IsFavorited = container.Followed,
            CreatedAtUnixSeconds = Math.Max(0, container.CreatedAt),
            Author = CircleService.MapCommentUserInfo(container.UgcUserInfo),
            Credits = DramaMapper.MapCredits(subDetail?.Celebrities ?? []),
            RelatedDramas = relatedDramas,
            IsAiGenerated =
                container.AiUsageType > 0
                || !string.IsNullOrWhiteSpace(container.AiLogoImageUrl)
                || (subDetail?.AiUsageType ?? 0) > 0
                || !string.IsNullOrWhiteSpace(subDetail?.AiLogoImageUrl),
        };
    }

    internal Task<IReadOnlyList<ShortVideoModel>> GetBatchDetailsAsync(
        IEnumerable<string> videoIds,
        CancellationToken cancellationToken
    ) =>
        MultiVideoDetailClient.FetchAsync(
            _appTransport,
            videoIds,
            nameof(videoIds),
            "短视频 ID",
            MapBatchShortVideo,
            cancellationToken
        );

    private static ShortVideoModel MapBatchShortVideo(string fallbackId, DramaDto dto)
    {
        string id = ValueNormalizer.First(dto.SeriesId, dto.SeriesIdNumber, fallbackId);
        string videoId = ValueNormalizer.First(
            dto.VideoId,
            dto.VideoList.Count > 0 ? dto.VideoList[0]?.VideoId : null,
            id
        );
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
        User author = dto.UgcUserInfo is not null
            ? new User
            {
                Id = ValueNormalizer.First(
                    dto.UgcUserInfo.UserId,
                    dto.UgcUserInfo.BaseInfo?.UserId
                ),
                Name = dto.UgcUserInfo.BaseInfo?.Name ?? string.Empty,
                Introduction = dto.UgcUserInfo.BaseInfo?.Description ?? string.Empty,
                AvatarUrl = dto.UgcUserInfo.BaseInfo?.AvatarUrl ?? string.Empty,
            }
            : new User();

        return new ShortVideoModel
        {
            Id = id,
            Title = ValueNormalizer.First(dto.SeriesTitle, dto.Title, dto.SeriesName),
            Description = ValueNormalizer.First(dto.SeriesIntro, dto.VideoDescription, dto.Intro),
            CoverUrl = DramaMapper.ResolveCover(dto),
            Duration = TimeSpan.FromSeconds(Math.Max(0, dto.DurationSeconds)),
            Author = author,
            Credits = DramaMapper.MapCredits(dto.Celebrities ?? []),
            CreatedAtUnixSeconds = Math.Max(0, createdAt),
            LikeCount = Math.Max(0, dto.DiggCount),
            FavoriteCount = Math.Max(0, dto.FollowedCount),
            PlayCount = Math.Max(0, playCount),
            IsLiked = dto.HasDigg,
            IsFavorited = dto.Followed,
            IsAiGenerated = dto.AiUsageType > 0 || !string.IsNullOrWhiteSpace(dto.AiLogoImageUrl),
        };
    }

    private static string NormalizeNumericId(string value, string paramName)
    {
        value = (value ?? string.Empty).Trim();
        if (!ValueNormalizer.IsNumericId(value))
        {
            throw new ArgumentException("ID 必须是有效的数字字符串。", paramName);
        }

        return value;
    }
}
