using System.Text;
using System.Text.Json;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Circle;
using PhoenixReadApi.Internal.Features.Circle;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Post;

using Drama = PhoenixReadApi.Drama;
using PostModel = PhoenixReadApi.Post;

/// <summary>图文帖子详情与映射服务。</summary>
internal sealed class PostService : PhoenixFeatureService
{
    internal PostService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<PostModel> GetDetailsAsync(
        string postId,
        CancellationToken cancellationToken
    )
    {
        postId = (postId ?? string.Empty).Trim();
        if (!ValueNormalizer.IsNumericId(postId))
        {
            throw new ArgumentException("ID 必须是有效的数字字符串。", nameof(postId));
        }

        AppCirclePostDetailPayload payload = new() { GroupIds = [postId], GroupType = 3 };

        AppResponse<AppCirclePostData> response = await _appTransport
            .PostAsync<AppCirclePostDetailPayload, AppCirclePostData>(
                "/novel/articleapi/post_data/multi_get/v1/",
                payload,
                commentRequest: false,
                cancellationToken
            )
            .ConfigureAwait(false);

        AppCirclePostItem post = response.Data?.Posts.FirstOrDefault(x => x.PostId == postId)
            ?? response.Data?.Posts.FirstOrDefault()
            ?? throw new PhoenixReadApiResponseException("未找到指定的图文内容。", "post");

        return MapPost(post);
    }

    internal static PostModel MapPost(AppCirclePostItem post)
    {
        AppCirclePostCommon common = post.Common;
        AppCirclePostStat stat = post.Stat;
        AppCirclePostContent content = common.Content;

        List<CircleImage> images = [];
        List<string> topics = [];

        if (!string.IsNullOrWhiteSpace(content.Text))
        {
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(content.Text);
                AppCirclePostMaterialContainer? container =
                    JsonAotSerializer.Deserialize<AppCirclePostMaterialContainer>(bytes);

                if (container?.Materials is not null)
                {
                    foreach (AppCirclePostMaterial material in container.Materials)
                    {
                        if (
                            string.Equals(
                                material.Type,
                                "img-list",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            foreach (AppCirclePostImageItem img in material.Data?.Images ?? [])
                            {
                                if (!string.IsNullOrWhiteSpace(img.WebUrl))
                                {
                                    images.Add(
                                        new CircleImage
                                        {
                                            Url = img.WebUrl,
                                            Width = img.Width,
                                            Height = img.Height,
                                        }
                                    );
                                }
                            }
                        }
                        else if (
                            string.Equals(
                                material.Type,
                                "tag_topic_mention",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            string tag = material.Data?.TopicTag?.Tag ?? string.Empty;
                            if (tag.Length > 0 && !topics.Contains(tag, StringComparer.Ordinal))
                            {
                                topics.Add(tag.StartsWith('#') ? tag : "#" + tag);
                            }
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // 如果富文本不是 JSON，安全降级
            }
        }

        if (images.Count == 0 && !string.IsNullOrWhiteSpace(common.Cover.Url))
        {
            images.Add(
                new CircleImage
                {
                    Url = common.Cover.Url,
                    Width = common.Cover.Width,
                    Height = common.Cover.Height,
                }
            );
        }

        foreach (AppCirclePostTextExt ext in content.TextExts ?? [])
        {
            if (ext.TextExt == 12 && !string.IsNullOrWhiteSpace(ext.Text))
            {
                string tag = ext.Text.StartsWith('#') ? ext.Text : "#" + ext.Text;
                if (!topics.Contains(tag, StringComparer.Ordinal))
                {
                    topics.Add(tag);
                }
            }
        }

        List<Drama> relatedDramas = [];
        foreach (AppCircleRelatedDrama d in post.Expand.Videos ?? [])
        {
            if (!string.IsNullOrWhiteSpace(d.SeriesId))
            {
                relatedDramas.Add(
                    new Drama
                    {
                        Id = d.SeriesId,
                        Title = d.Title,
                        CoverUrl = d.CoverUrl,
                        Description = d.Introduction,
                        EpisodeCount = Math.Max(0, d.EpisodeCount),
                    }
                );
            }
        }

        string title = ValueNormalizer.First(common.Title, content.PureText, string.Empty);
        return new PostModel
        {
            Id = post.PostId,
            Title = title,
            PureText = content.PureText,
            Images = images,
            Topics = topics,
            Author = CircleService.MapCommentUserInfo(common.UserInfo),
            CreatedAtUnixSeconds = Math.Max(0, common.CreatedAt),
            LikeCount = Math.Max(0, stat.DiggCount),
            CommentCount = Math.Max(0, stat.ReplyCount),
            FavoriteCount = Math.Max(0, stat.CollectCount),
            IsLiked = post.UserAction.UserDigg,
            IsCollected = post.UserAction.UserCollect,
            RelatedDramas = relatedDramas,
        };
    }
}
