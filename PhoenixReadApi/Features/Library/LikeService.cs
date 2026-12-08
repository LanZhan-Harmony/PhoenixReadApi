using System.Globalization;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Circle;
using PhoenixReadApi.Internal.Contracts.App.Comment;
using PhoenixReadApi.Internal.Contracts.App.Library;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Features.Circle;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Library;

using Drama = PhoenixReadApi.Drama;
using User = PhoenixReadApi.User;

/// <summary>剧集点赞列表以及分集点赞操作。</summary>
internal sealed class LikeService : LibraryServiceBase
{
    internal LikeService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<PhoenixOperationResult> SetDramaEpisodeLikeAsync(
        string dramaId,
        string videoId,
        bool active,
        CancellationToken cancellationToken
    )
    {
        dramaId = NormalizeDramaId(dramaId);
        videoId = NormalizeVideoId(videoId);
        _ = long.TryParse(dramaId, CultureInfo.InvariantCulture, out long bookId);
        AppResponse<AppOperationResponse> response = await _appTransport
            .PostAsync<AppArticleActionPayload, AppOperationResponse>(
                "/novel/articleapi/do_action/v1/",
                new AppArticleActionPayload
                {
                    ObjectId = dramaId,
                    ObjectType = 6,
                    ActionType = active ? 3 : 4,
                    ActionCategory = 1,
                    ActionReasonRemark = active ? "like_click" : "cancel_like",
                    BusinessParameter = new AppArticleActionBusinessParameter
                    {
                        BookId = bookId,
                        VideoId = videoId,
                        HasAigcContent = false,
                        ModifyCount = 0,
                        SharkParameter = new AppSharkParameter(),
                    },
                },
                commentRequest: false,
                cancellationToken,
                retryMode: AppRequestRetryMode.NoRetry
            )
            .ConfigureAwait(false);
        return Succeeded(response.Message);
    }

    internal async Task<PhoenixOperationResult> SetShortVideoLikeAsync(
        string videoId,
        bool active,
        CancellationToken cancellationToken
    )
    {
        videoId = NormalizeVideoId(videoId);
        AppResponse<AppOperationResponse> response = await _appTransport
            .PostAsync<AppArticleActionPayload, AppOperationResponse>(
                "/novel/articleapi/do_action/v1/",
                new AppArticleActionPayload
                {
                    ObjectId = videoId,
                    ObjectType = 10,
                    ActionType = active ? 3 : 4,
                    ActionCategory = 1,
                    ActionReasonRemark = active ? "like_click" : "cancel_like",
                    BusinessParameter = new AppArticleActionBusinessParameter
                    {
                        BookId = 0,
                        VideoId = string.Empty,
                        HasAigcContent = false,
                        ModifyCount = 0,
                        SharkParameter = new AppSharkParameter(),
                    },
                },
                commentRequest: false,
                cancellationToken,
                retryMode: AppRequestRetryMode.NoRetry
            )
            .ConfigureAwait(false);
        return Succeeded(response.Message);
    }

    internal async Task<PhoenixOperationResult> SetPostLikeAsync(
        string postId,
        bool active,
        CancellationToken cancellationToken
    )
    {
        postId = NormalizeVideoId(postId);
        AppResponse<AppOperationResponse> response = await _appTransport
            .PostAsync<AppArticleActionPayload, AppOperationResponse>(
                "/novel/articleapi/do_action/v1/",
                new AppArticleActionPayload
                {
                    ObjectId = postId,
                    ObjectType = 16,
                    ActionType = active ? 3 : 4,
                    ActionCategory = 1,
                    ActionReasonRemark = active ? "like_click" : "cancel_like",
                    BusinessParameter = new AppArticleActionBusinessParameter
                    {
                        BookId = 0,
                        HasAigcContent = false,
                        ModifyCount = 0,
                        SharkParameter = new AppSharkParameter(),
                    },
                },
                commentRequest: false,
                cancellationToken,
                retryMode: AppRequestRetryMode.NoRetry
            )
            .ConfigureAwait(false);
        return Succeeded(response.Message);
    }

    internal async Task<LikePage> GetLikesAsync(
        int offset,
        int count,
        CancellationToken cancellationToken
    )
    {
        ValidatePage(count, offset);
        AppResponse<AppUserActionData> response = await _appTransport
            .GetAsync<AppUserActionData>(
                "/reading/ugc/action/mget/v",
                [
                    new("count", count.ToString(CultureInfo.InvariantCulture)),
                    new("object_type_list", "6,15,10"),
                    new("offset", offset.ToString(CultureInfo.InvariantCulture)),
                    new("action_type", "3"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);
        AppUserActionData data = response.Data ?? new();
        return new LikePage
        {
            Items = MapLikes(data),
            Total = data.Total,
            NextOffset = data.NextOffset,
            HasMore = data.HasMore,
        };
    }

    internal static IReadOnlyList<LikeItem> MapLikes(AppUserActionData? data)
    {
        if (data is null)
        {
            return [];
        }

        List<LikeItem> result = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (AppUserActionRecord? record in data.Items ?? [])
        {
            if (record is null)
            {
                continue;
            }

            LikeItem? mapped = MapLikeItem(record);
            if (mapped is null)
            {
                continue;
            }

            string dedupKey = mapped.Target.Value switch
            {
                Drama d => "d:" + d.Id + ":" + mapped.VideoId,
                VideoAlbum a => "a:" + a.Id + ":" + mapped.VideoId,
                ShortVideo sv => "sv:" + sv.Id,
                Post p => "p:" + p.Id,
                _ => string.Empty,
            };
            if (dedupKey.Length > 0 && seen.Add(dedupKey))
            {
                result.Add(mapped);
            }
        }

        return result;
    }

    private static LikeItem? MapLikeItem(AppUserActionRecord item)
    {
        AppCirclePostItem? postItem = item.PostData ?? item.Post;
        if (postItem is not null && ValueNormalizer.IsNumericId(postItem.PostId))
        {
            Post post = CircleService.MapCirclePost(postItem);
            if (post.Id.Length > 0)
            {
                return new LikeItem { Target = post };
            }
        }

        DramaDto? vdi = item.VideoDetailContainer?.VideoDetail;
        if (vdi is not null)
        {
            string vid = ValueNormalizer.First(vdi.SeriesId, vdi.SeriesIdNumber);
            if (ValueNormalizer.IsNumericId(vid))
            {
                bool isAlbumVideo =
                    string.Equals(
                        item.VideoCategoryType,
                        "pugc_album_video",
                        StringComparison.OrdinalIgnoreCase
                    ) || ValueNormalizer.IsNumericId(vdi.EffectiveAlbumId);
                User author = MapActionUser(vdi.UgcUserInfo);
                if (isAlbumVideo)
                {
                    string albumId = ValueNormalizer.IsNumericId(vdi.EffectiveAlbumId)
                        ? vdi.EffectiveAlbumId
                        : vid;
                    VideoAlbum album = new()
                    {
                        Id = albumId,
                        Title = ValueNormalizer.First(vdi.SeriesTitle, vdi.Title, vdi.SeriesName),
                        Description = ValueNormalizer.First(
                            vdi.SeriesIntro,
                            vdi.VideoDescription,
                            vdi.Intro
                        ),
                        CoverUrl = DramaMapper.ResolveCover(vdi),
                        VideoCount = Math.Max(0, vdi.EpisodeCount),
                        IsAiGenerated =
                            vdi.AiUsageType > 0 || !string.IsNullOrWhiteSpace(vdi.AiLogoImageUrl),
                        Author = author,
                    };
                    return new LikeItem
                    {
                        Target = album,
                        VideoId = vid,
                        Episode = Math.Max(0, vdi.VideoList.FirstOrDefault()?.Episode ?? 0),
                    };
                }

                long createdAt = long.TryParse(
                    vdi.CreateTime,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out long parsedCreatedAt
                )
                    ? parsedCreatedAt
                    : 0;
                ShortVideo shortVideo = new()
                {
                    Id = vid,
                    VideoId = vid,
                    Title = ValueNormalizer.First(vdi.SeriesTitle, vdi.Title, vdi.SeriesName),
                    Description = ValueNormalizer.First(
                        vdi.SeriesIntro,
                        vdi.VideoDescription,
                        vdi.Intro
                    ),
                    CoverUrl = DramaMapper.ResolveCover(vdi),
                    Duration = TimeSpan.FromSeconds(Math.Max(0, vdi.DurationSeconds)),
                    Author = author,
                    CreatedAtUnixSeconds = createdAt,
                    LikeCount = Math.Max(0, vdi.DiggCount),
                    IsLiked = true,
                    IsAiGenerated =
                        vdi.AiUsageType > 0 || !string.IsNullOrWhiteSpace(vdi.AiLogoImageUrl),
                };
                return new LikeItem { Target = shortVideo, VideoId = vid };
            }
        }

        if (item.Video is null)
        {
            return null;
        }

        AppUserActionVideoData video = item.Video;
        AppUserActionSeriesDetail dramaDto = video.Series ?? new();
        string seriesId = ValueNormalizer.First(dramaDto.SeriesId, video.SeriesId).Trim();
        if (!ValueNormalizer.IsNumericId(seriesId))
        {
            return null;
        }

        string episodeVideoId = ValueNormalizer.First(video.VideoId, seriesId).Trim();
        Drama drama = DramaMapper.FromAction(
            seriesId,
            dramaDto.Title,
            ValueNormalizer.First(dramaDto.Introduction, video.Description),
            ValueNormalizer.First(dramaDto.CoverUrl, video.CoverUrl),
            Math.Max(dramaDto.EpisodeCount, video.EpisodeCount),
            dramaDto.Status,
            dramaDto.Tags
        );
        return new LikeItem
        {
            Target = drama,
            VideoId = ValueNormalizer.IsNumericId(episodeVideoId) ? episodeVideoId : string.Empty,
            Episode = Math.Max(0, video.Episode),
            LikedAtUnixMilliseconds = Math.Max(0, video.LikedAtMilliseconds),
        };
    }

    private static User MapActionUser(DramaCreatorUserDto? ugcUser)
    {
        if (ugcUser is null)
        {
            return new User();
        }

        string userId = ValueNormalizer.First(ugcUser.UserId, ugcUser.BaseInfo?.UserId);
        if (!ValueNormalizer.IsNumericId(userId))
        {
            userId = string.Empty;
        }

        return new User
        {
            Id = userId,
            Name = ugcUser.BaseInfo?.Name ?? string.Empty,
            Introduction = ugcUser.BaseInfo?.Description ?? string.Empty,
            AvatarUrl = ugcUser.BaseInfo?.AvatarUrl ?? string.Empty,
        };
    }
}
