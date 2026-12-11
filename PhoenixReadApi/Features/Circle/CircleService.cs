using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Circle;
using PhoenixReadApi.Internal.Contracts.App.Comment;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Circle;

using Drama = PhoenixReadApi.Drama;
using Post = PhoenixReadApi.Post;
using ShortVideo = PhoenixReadApi.ShortVideo;
using User = PhoenixReadApi.User;

/// <summary>红果圈（演职人员/创作者粉丝圈混合流）业务服务。</summary>
internal sealed class CircleService : PhoenixFeatureService
{
    private const int MaxPageSize = 50;

    internal CircleService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    /// <summary>获取指定用户/演职人员的红果圈 Feed 混合流。</summary>
    internal async Task<CirclePage> GetUserCircleAsync(
        string userId,
        string cursor,
        int count,
        CancellationToken cancellationToken
    )
    {
        userId = NormalizeUserId(userId);
        ValidateCount(count);
        cursor = NormalizeCursor(cursor);

        AppCircleFeedPayload payload = new()
        {
            Count = count,
            Cursor = cursor,
            TabType = 7,
            TargetUserId = userId,
            CommentSource = 1506,
            Sort = "smart_hot_desc",
            ProfileUserType = 0,
        };

        AppResponse<AppCircleFeedData> response = await _appTransport
            .PostAsync<AppCircleFeedPayload, AppCircleFeedData>(
                "/novel/commentapi/user/profile/" + userId + "/v1",
                payload,
                commentRequest: true,
                cancellationToken,
                commentSource: 1506
            )
            .ConfigureAwait(false);

        AppCircleFeedData data = response.Data ?? new();
        List<CircleItem> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];

        foreach (AppCircleFeedItem? record in data.Items ?? [])
        {
            if (record is null)
            {
                continue;
            }

            if (record is { DataType: 1, Video: not null })
            {
                ShortVideo video = MapFeedVideoItem(record.Video);
                if (video.Id.Length > 0 && seen.Add("v:" + video.Id))
                {
                    items.Add(video);
                }
            }
            else if (record is { DataType: 3, Post: not null })
            {
                Post post = MapFeedPostItem(record.Post);
                if (post.Id.Length > 0 && seen.Add("p:" + post.Id))
                {
                    items.Add(post);
                }
            }
        }

        return new CirclePage
        {
            Items = items,
            Cursor = data.ListInfo?.Cursor ?? string.Empty,
            HasMore = data.ListInfo?.HasMore ?? false,
            Total = TabTotal(data.Tabs, 7),
        };
    }

    /// <summary>获取指定图文帖子的完整正文、高清多图与关联短剧。</summary>
    private static ShortVideo MapFeedVideoItem(AppCircleVideoItem video)
    {
        AppCircleVideoCommon common = video.Common;
        AppCircleVideoStat stat = video.Stat;
        AppCircleRelatedDrama? relatedDrama = video.Expand.Videos.FirstOrDefault();
        string id = ValueNormalizer.First(video.VideoId, string.Empty);

        return new ShortVideo
        {
            Id = id,
            VideoId = id,
            Title = ValueNormalizer.First(common.Title, string.Empty),
            Description = ValueNormalizer.First(common.Introduction, string.Empty),
            CoverUrl = ValueNormalizer.First(common.CoverUrl, string.Empty),
            Author = MapCommentUserInfo(common.UserInfo),
            CreatedAtUnixSeconds = Math.Max(0, common.CreatedAt),
            LikeCount = Math.Max(0, stat.DiggCount),
            CommentCount = Math.Max(0, stat.FollowedCount),
            PlayCount = Math.Max(0, stat.PlayCount),
            IsAiGenerated =
                video.AiUsageType > 0 || !string.IsNullOrWhiteSpace(video.AiLogoImageUrl),
            RelatedDramas =
                relatedDrama is not null && relatedDrama.SeriesId.Length > 0
                    ?
                    [
                        new Drama
                        {
                            Id = relatedDrama.SeriesId,
                            Title = relatedDrama.Title,
                            CoverUrl = relatedDrama.CoverUrl,
                        },
                    ]
                    : [],
        };
    }

    private static Post MapFeedPostItem(AppCirclePostItem post)
    {
        AppCirclePostCommon common = post.Common;
        AppCirclePostStat stat = post.Stat;
        AppCircleRelatedDrama? relatedDrama = post.Expand.Videos.FirstOrDefault();
        string id = ValueNormalizer.First(post.PostId, string.Empty);
        string text = ValueNormalizer.First(common.Content.PureText, common.Title, string.Empty);
        List<CircleImage> images = !string.IsNullOrWhiteSpace(common.Cover.Url)
            ?
            [
                new CircleImage
                {
                    Url = common.Cover.Url,
                    Width = common.Cover.Width,
                    Height = common.Cover.Height,
                },
            ]
            : [];

        return new Post
        {
            Id = id,
            Title = ValueNormalizer.First(common.Title, text),
            PureText = text,
            Images = images,
            Author = MapCommentUserInfo(common.UserInfo),
            CreatedAtUnixSeconds = Math.Max(0, common.CreatedAt),
            LikeCount = Math.Max(0, stat.DiggCount),
            CommentCount = Math.Max(0, stat.ReplyCount),
            RelatedDramas =
                relatedDrama is not null && relatedDrama.SeriesId.Length > 0
                    ?
                    [
                        new Drama
                        {
                            Id = relatedDrama.SeriesId,
                            Title = relatedDrama.Title,
                            CoverUrl = relatedDrama.CoverUrl,
                        },
                    ]
                    : [],
        };
    }

    internal static User MapCommentUserInfo(AppCommentUserInfo? info)
    {
        if (info is null)
        {
            return new User();
        }

        AppCommentUserBaseInfo? baseInfo = info.BaseInfo;
        string id = ValueNormalizer.First(info.Id, baseInfo?.UserId, string.Empty);
        string name = ValueNormalizer.First(info.Name, baseInfo?.Name, string.Empty);
        string avatar = ValueNormalizer.First(info.AvatarUrl, baseInfo?.AvatarUrl, string.Empty);
        string intro = ValueNormalizer.First(
            info.Introduction,
            info.Description,
            baseInfo?.Description,
            string.Empty
        );

        return new User
        {
            Id = id,
            Name = name,
            AvatarUrl = avatar,
            Introduction = intro,
        };
    }

    private static long TabTotal(IReadOnlyList<AppUserProfileTab>? tabs, int tabType)
    {
        if (tabs is null)
        {
            return 0;
        }

        foreach (AppUserProfileTab tab in tabs)
        {
            if (tab.Type == tabType)
            {
                return Math.Max(0, tab.Total);
            }
        }

        return 0;
    }

    private static string NormalizeNumericId(string value, string paramName)
    {
        string normalized = (value ?? string.Empty).Trim();
        if (!ValueNormalizer.IsNumericId(normalized))
        {
            throw new ArgumentException("标识 ID 必须为纯数字字符串。", paramName);
        }
        return normalized;
    }

    private static void ValidateCount(int count)
    {
        if (count is < 1 or > MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                $"请求数量必须在 1 到 {MaxPageSize} 之间。"
            );
        }
    }

    private static string NormalizeCursor(string cursor)
    {
        cursor = (cursor ?? string.Empty).Trim();
        if (cursor.Length > 8192 || cursor.Any(static c => c is '\r' or '\n' or '\0'))
        {
            throw new ArgumentException("游标无效。", nameof(cursor));
        }
        return cursor;
    }
}
