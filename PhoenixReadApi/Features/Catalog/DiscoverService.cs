using System.Globalization;
using System.Text;
using PhoenixReadApi.Internal.Contracts.App.Catalog;
using PhoenixReadApi.Internal.Contracts.App.Search;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Features.Search;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Catalog;

using Drama = PhoenixReadApi.Drama;
using Post = PhoenixReadApi.Post;
using ShortVideo = PhoenixReadApi.ShortVideo;
using User = PhoenixReadApi.User;
using VideoAlbum = PhoenixReadApi.VideoAlbum;

/// <summary>负责 App 首页频道流式瀑布流发现能力。</summary>
internal sealed class DiscoverService : PhoenixFeatureService
{
    internal DiscoverService(PhoenixReadClientRuntime runtime)
        : base(runtime) { }

    internal async Task<DiscoverPage> GetDiscoverPageAsync(
        DiscoverChannel channel,
        DramaType? subType,
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, "不支持的发现频道。");
        }

        if (subType.HasValue && !Enum.IsDefined(subType.Value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(subType),
                subType,
                "不支持的短剧子筛选类型。"
            );
        }

        if (channel != DiscoverChannel.Comprehensive && subType.HasValue)
        {
            throw new ArgumentException(
                "仅综合频道（Comprehensive）支持按短剧类型筛选。",
                nameof(subType)
            );
        }

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            return await FetchCellChangeAsync(channel, cursor, cancellationToken)
                .ConfigureAwait(false);
        }

        (string requestTab, string bottomTab, int responseTab) = ResolveChannel(channel);
        string selectedItems = ResolveSelectedItems(channel, subType);

        List<KeyValuePair<string, string>> query =
        [
            new("tab_type", requestTab),
            new("bottom_tab_type", bottomTab),
            new("bottom_tab_type_list", "7,0,1,5,2,4"),
            new("offset", "0"),
            new("client_req_type", "4"),
            new("client_template", "12"),
            new("user_is_login", UserIsLogin),
        ];

        if (!string.IsNullOrEmpty(selectedItems))
        {
            query.Add(new("selected_items", selectedItems));
        }

        AppBookmallTabResponse tabResponse = await _appTransport
            .GetRootAsync<AppBookmallTabResponse>(
                "/reading/bookapi/bookmall/tab/v",
                query,
                cancellationToken,
                skipDeviceAndSignature: true
            )
            .ConfigureAwait(false);

        List<DiscoverItem> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];

        IReadOnlyList<AppBookmallTabItemDto> tabItems = tabResponse.Data?.TabItems ?? [];
        AppBookmallTabItemDto? matchedTab = tabItems.FirstOrDefault(t =>
            t.TabType == responseTab && t.CellData is { Count: > 0 }
        )
            ?? tabItems.FirstOrDefault(t =>
                t.TabType.ToString(CultureInfo.InvariantCulture) == requestTab
                && t.CellData is { Count: > 0 }
            )
            ?? tabItems.FirstOrDefault(t => t.TabType == responseTab)
            ?? tabItems.FirstOrDefault();

        DiscoverCellChangeState? continuation = null;

        if (matchedTab is not null)
        {
            continuation = FindContinuation(matchedTab, responseTab, selectedItems);
            if (
                !(
                    channel == DiscoverChannel.Comprehensive
                    && subType.HasValue
                    && continuation is not null
                )
            )
            {
                foreach (AppBookmallCellDto cell in matchedTab.CellData ?? [])
                {
                    ExtractCellContent(cell, channel, items, seen);
                }
            }
        }

        string nextCursor = string.Empty;
        bool hasMore = false;

        if (continuation is not null && !string.IsNullOrWhiteSpace(continuation.CellId))
        {
            if (items.Count == 0)
            {
                try
                {
                    AppBookmallCellChangeResponse changeResponse = await FetchCellChangeCoreAsync(
                            continuation,
                            cancellationToken
                        )
                        .ConfigureAwait(false);

                    ExtractCellChangeData(changeResponse.Data, channel, items, seen);

                    hasMore = changeResponse.Data.HasMore;
                    if (hasMore && changeResponse.Data.NextOffset > continuation.Offset)
                    {
                        DiscoverCellChangeState nextState = continuation with
                        {
                            Offset = changeResponse.Data.NextOffset,
                            SessionId = !string.IsNullOrWhiteSpace(changeResponse.Data.SessionId)
                                ? changeResponse.Data.SessionId
                                : continuation.SessionId,
                        };
                        nextCursor = EncodeCursor(nextState);
                    }
                }
                catch (Exception)
                {
                    // 首批 change 失败时回退为已有 tab 内容
                }
            }
            else
            {
                hasMore = true;
                nextCursor = EncodeCursor(continuation);
            }
        }

        return new DiscoverPage
        {
            Items = items,
            Cursor = nextCursor,
            HasMore = hasMore,
        };
    }

    private async Task<DiscoverPage> FetchCellChangeAsync(
        DiscoverChannel channel,
        string cursor,
        CancellationToken cancellationToken
    )
    {
        DiscoverCellChangeState state = DecodeCursor(cursor);
        AppBookmallCellChangeResponse changeResponse = await FetchCellChangeCoreAsync(
                state,
                cancellationToken
            )
            .ConfigureAwait(false);

        List<DiscoverItem> items = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];

        ExtractCellChangeData(changeResponse.Data, channel, items, seen);

        string nextCursor = string.Empty;
        if (changeResponse.Data.HasMore && changeResponse.Data.NextOffset > state.Offset)
        {
            DiscoverCellChangeState nextState = state with
            {
                Offset = changeResponse.Data.NextOffset,
                SessionId = !string.IsNullOrWhiteSpace(changeResponse.Data.SessionId)
                    ? changeResponse.Data.SessionId
                    : state.SessionId,
            };
            nextCursor = EncodeCursor(nextState);
        }

        return new DiscoverPage
        {
            Items = items,
            Cursor = nextCursor,
            HasMore = changeResponse.Data.HasMore && nextCursor.Length > 0,
        };
    }

    private Task<AppBookmallCellChangeResponse> FetchCellChangeCoreAsync(
        DiscoverCellChangeState state,
        CancellationToken cancellationToken
    )
    {
        List<KeyValuePair<string, string>> query =
        [
            new("cell_id", state.CellId),
            new("offset", state.Offset.ToString(CultureInfo.InvariantCulture)),
            new("limit", "20"),
            new("change_type", "0"),
            new("tab_type", state.TabType),
            new("show_type", state.ShowType),
            new("client_req_type", "2"),
            new("session_id", state.SessionId),
            new("user_is_login", UserIsLogin),
        ];

        if (!string.IsNullOrWhiteSpace(state.ClientTemplate))
        {
            query.Add(new("client_template", state.ClientTemplate));
        }

        if (!string.IsNullOrWhiteSpace(state.SelectedItems))
        {
            query.Add(new("selected_items", state.SelectedItems));
        }

        return _appTransport.GetRootAsync<AppBookmallCellChangeResponse>(
            "/reading/bookapi/bookmall/cell/change/v",
            query,
            cancellationToken
        );
    }

    private static void ExtractCellChangeData(
        AppBookmallCellChangeData data,
        DiscoverChannel channel,
        List<DiscoverItem> items,
        HashSet<string> seen
    )
    {
        ExtractCellView(data.CellView, channel, items, seen);
        foreach (AppBookmallCellDto cell in data.CellData ?? [])
        {
            ExtractCellContent(cell, channel, items, seen);
        }
    }

    private static void ExtractCellView(
        AppBookmallCellViewDto? cellView,
        DiscoverChannel channel,
        List<DiscoverItem> items,
        HashSet<string> seen
    )
    {
        if (cellView is null)
        {
            return;
        }

        foreach (DramaDto dto in cellView.VideoData ?? [])
        {
            AddVideoItem(dto, items, seen);
        }

        foreach (AppSearchPostDto post in cellView.PostData ?? [])
        {
            AddPost(post, items, seen);
        }

        foreach (AppBookmallCellDto cell in cellView.CellData ?? [])
        {
            ExtractCellContent(cell, channel, items, seen);
        }

        foreach (AppSearchBookDto book in cellView.BookData ?? [])
        {
            AddBookItem(book, channel, items, seen);
        }
    }

    private static void ExtractCellContent(
        AppBookmallCellDto cell,
        DiscoverChannel channel,
        List<DiscoverItem> items,
        HashSet<string> seen
    )
    {
        if (cell is null)
        {
            return;
        }

        foreach (DramaDto dto in cell.VideoData ?? [])
        {
            AddVideoItem(dto, items, seen);
        }

        foreach (AppSearchPostDto post in cell.PostData ?? [])
        {
            AddPost(post, items, seen);
        }

        if (cell.VideoDetail is { } directDetail)
        {
            if (directDetail.VideoList is { Count: > 0 } nestedVideos)
            {
                foreach (DramaDto item in nestedVideos)
                {
                    AddVideoItem(item, items, seen, directDetail.SeriesPlayCount);
                }
            }
            else if (directDetail.VideoDetailList is { Count: > 0 } nestedDetails)
            {
                foreach (DramaVideoDetailDto item in nestedDetails)
                {
                    AddDramaFromDetail(item, items, seen);
                }
            }
            else
            {
                AddDramaFromDetail(directDetail, items, seen);
            }
        }

        foreach (AppSearchBookDto book in cell.BookData ?? [])
        {
            AddBookItem(book, channel, items, seen);
        }

        foreach (AppBookmallCellDto nested in cell.CellData ?? [])
        {
            ExtractCellContent(nested, channel, items, seen);
        }
    }

    private static void AddVideoItem(
        DramaDto? dto,
        List<DiscoverItem> items,
        HashSet<string> seen,
        string? playCountOverride = null
    )
    {
        if (dto is null)
        {
            return;
        }

        if (dto.AlbumInfo is not null)
        {
            string albumId = dto.AlbumInfo.EffectiveAlbumId;
            if (albumId.Length > 0 && seen.Add("va:" + albumId))
            {
                long playCount = Math.Max(
                    ValueNormalizer.Heat(dto.PlayCount),
                    dto.AlbumInfo.PlayCount
                );
                long heat = ValueNormalizer.Heat(
                    ValueNormalizer.First(dto.AlbumInfo.HotScoreText, dto.RecText)
                );
                string remark = ValueNormalizer.First(
                    dto.AlbumInfo.SubTitles.Count > 0 ? dto.AlbumInfo.SubTitles[0] : null,
                    string.Empty
                );
                long createdAt = long.TryParse(
                    dto.AlbumInfo.CreateTime,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out long parsedCreatedAt
                )
                    ? parsedCreatedAt
                    : 0;
                items.Add(
                    new VideoAlbum
                    {
                        Id = albumId,
                        Title = ValueNormalizer.First(dto.AlbumInfo.Title, dto.Title),
                        Description = ValueNormalizer.First(dto.AlbumInfo.Intro, dto.Intro),
                        CoverUrl = ValueNormalizer.First(dto.AlbumInfo.Cover, dto.SeriesCover),
                        VideoCount = Math.Max(0, dto.AlbumInfo.EpisodeCount),
                        PlayCount = Math.Max(0, playCount),
                        Heat = Math.Max(0, heat),
                        LikeCount = Math.Max(dto.DiggCount, dto.AlbumInfo.DiggCount),
                        FavoriteCount = Math.Max(0, dto.AlbumInfo.FollowedCount),
                        Status = DramaMapper.ReleaseStatusFromValue(
                            dto.AlbumInfo.SeriesStatus,
                            remark
                        ),
                        Remark = remark,
                        CreatedAtUnixSeconds = Math.Max(0, createdAt),
                        IsAiGenerated =
                            dto.AiUsageType > 0
                            || !string.IsNullOrWhiteSpace(dto.AiLogoImageUrl)
                            || dto.AlbumInfo.AiUsageType > 0
                            || !string.IsNullOrWhiteSpace(dto.AlbumInfo.AiLogoImageUrl),
                        Author = MapCreatorUser(dto.AlbumInfo.UgcUserInfo),
                    }
                );
            }
            return;
        }

        if (dto.ContentType == 1001)
        {
            string vid = ValueNormalizer.First(dto.SeriesId, dto.SeriesIdNumber, dto.VideoId);
            if (ValueNormalizer.IsNumericId(vid) && seen.Add("sv:" + vid))
            {
                long playCount = ValueNormalizer.Heat(
                    ValueNormalizer.First(dto.SeriesPlayCount, dto.PlayCount, playCountOverride)
                );
                long createdAt = long.TryParse(
                    dto.CreateTime,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out long parsedCreatedAt
                )
                    ? parsedCreatedAt
                    : 0;
                items.Add(
                    new ShortVideo
                    {
                        Id = vid,
                        Title = ValueNormalizer.First(dto.SeriesTitle, dto.Title, dto.SeriesName),
                        Description = ValueNormalizer.First(
                            dto.SeriesIntro,
                            dto.VideoDescription,
                            dto.Intro
                        ),
                        CoverUrl = DramaMapper.ResolveCover(dto),
                        Duration = TimeSpan.FromSeconds(Math.Max(0, dto.DurationSeconds)),
                        Author = MapCreatorUser(dto.UgcUserInfo),
                        CreatedAtUnixSeconds = Math.Max(0, createdAt),
                        LikeCount = Math.Max(dto.DiggCount, dto.DiggedCount),
                        FavoriteCount = Math.Max(0, dto.FollowedCount),
                        PlayCount = Math.Max(0, playCount),
                        IsLiked = dto.HasDigg,
                        IsFavorited = dto.Followed,
                        IsAiGenerated =
                            dto.AiUsageType > 0 || !string.IsNullOrWhiteSpace(dto.AiLogoImageUrl),
                    }
                );
            }
            return;
        }

        Drama drama = DramaMapper.FromDto(dto, "短剧");
        if (drama.Id.Length > 0 && seen.Add("d:" + drama.Id))
        {
            items.Add(drama);
        }
    }

    private static void AddDramaFromDetail(
        DramaVideoDetailDto? detail,
        List<DiscoverItem> items,
        HashSet<string> seen
    )
    {
        if (detail is null)
        {
            return;
        }

        Drama drama = DramaMapper.FromVideoDetail(detail, "短剧");
        if (drama.Id.Length > 0 && seen.Add("d:" + drama.Id))
        {
            items.Add(drama);
        }
    }

    private static void AddPost(
        AppSearchPostDto? postDto,
        List<DiscoverItem> items,
        HashSet<string> seen
    )
    {
        if (postDto is null)
        {
            return;
        }

        Post post = SearchService.MapSearchPost(postDto);
        if (post.Id.Length > 0 && seen.Add("p:" + post.Id))
        {
            items.Add(post);
        }
    }

    private static void AddBookItem(
        AppSearchBookDto? book,
        DiscoverChannel channel,
        List<DiscoverItem> items,
        HashSet<string> seen
    )
    {
        if (
            book is null
            || string.IsNullOrWhiteSpace(book.BookId)
            || string.IsNullOrWhiteSpace(book.BookName)
        )
        {
            return;
        }

        List<string> tags = [];
        foreach (DramaTagDto tag in book.Tags ?? [])
        {
            if (!string.IsNullOrWhiteSpace(tag?.Name))
            {
                string trimmed = tag.Name.Trim();
                if (!tags.Contains(trimmed, StringComparer.Ordinal))
                {
                    tags.Add(trimmed);
                }
            }
        }

        foreach (string schemaTag in book.CategorySchema ?? [])
        {
            if (!string.IsNullOrWhiteSpace(schemaTag))
            {
                string trimmed = schemaTag.Trim();
                if (!tags.Contains(trimmed, StringComparer.Ordinal))
                {
                    tags.Add(trimmed);
                }
            }
        }

        (ReleaseStatus status, string statusText) = ValueNormalizer.NovelStatus(
            book.CreationStatus
        );

        bool isAudio =
            channel == DiscoverChannel.Audiobook
            || book.BookType == "1"
            || book.Genre == "4"
            || book.GenreType == 1;
        if (isAudio)
        {
            if (!seen.Add("a:" + book.BookId))
            {
                return;
            }

            items.Add(
                new Audiobook
                {
                    Id = book.BookId,
                    Title = book.BookName,
                    Author = new User { Name = book.Author },
                    Description = book.Abstract,
                    Category = book.Category,
                    Status = status,
                    StatusText = statusText,
                    CoverUrl = ValueNormalizer.First(
                        book.AudioThumbUrlHd,
                        book.AudioThumbUri,
                        book.CoverUrl,
                        string.Empty
                    ),
                    ListenCount = Math.Max(book.ListenCount, book.ReadCount),
                    Score = ValueNormalizer.Score(book.Score),
                    SerialCount = book.SerialCount,
                    Tags = tags,
                }
            );
            return;
        }

        bool isComic =
            channel == DiscoverChannel.Comic || book.GenreType == 110 || book.Genre == "1";
        if (isComic)
        {
            if (!seen.Add("c:" + book.BookId))
            {
                return;
            }

            items.Add(
                new Comic
                {
                    Id = book.BookId,
                    Title = book.BookName,
                    ShortTitle = book.BookShortName,
                    Author = new User { Name = book.Author },
                    Description = book.Abstract,
                    Category = book.Category,
                    Status = status,
                    StatusText = statusText,
                    CoverUrl = book.CoverUrl,
                    Score = ValueNormalizer.Score(book.Score),
                    SerialCount = book.SerialCount,
                    ReadCount = book.ReadCount,
                    Tags = tags,
                }
            );
            return;
        }

        if (!seen.Add("n:" + book.BookId))
        {
            return;
        }

        items.Add(
            new Novel
            {
                Id = book.BookId,
                Title = book.BookName,
                ShortTitle = book.BookShortName,
                Author = new User { Name = book.Author },
                Description = book.Abstract,
                Category = book.Category,
                Status = status,
                StatusText = statusText,
                CoverUrl = book.CoverUrl,
                Score = ValueNormalizer.Score(book.Score),
                SerialCount = book.SerialCount,
                ReadCount = book.ReadCount,
                Tags = tags,
            }
        );
    }

    private static User MapCreatorUser(DramaCreatorUserDto? ugcUser)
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

    private static DiscoverCellChangeState? FindContinuation(
        AppBookmallTabItemDto tab,
        int expectedTabType,
        string selectedItems
    )
    {
        if (string.IsNullOrWhiteSpace(tab.SessionId))
        {
            return null;
        }

        DiscoverCellChangeState? fallback = null;
        string effectiveTabType =
            tab.TabType != 0
                ? tab.TabType.ToString(CultureInfo.InvariantCulture)
                : expectedTabType.ToString(CultureInfo.InvariantCulture);

        foreach (AppBookmallCellDto cell in tab.CellData ?? [])
        {
            string id = !string.IsNullOrWhiteSpace(cell.CellIdStr) ? cell.CellIdStr : cell.CellId;
            if (string.IsNullOrWhiteSpace(id) || cell.ShowType == 0)
            {
                continue;
            }

            DiscoverCellChangeState state = new()
            {
                CellId = id,
                SessionId = tab.SessionId,
                ShowType = cell.ShowType.ToString(CultureInfo.InvariantCulture),
                TabType = effectiveTabType,
                ClientTemplate = tab.ClientTemplate,
                SelectedItems = selectedItems,
                Offset = cell.NextOffset > 0 ? cell.NextOffset : 0,
            };

            if ((cell.CellData?.Count ?? 0) > 0)
            {
                return state;
            }

            fallback ??= state;
        }

        return fallback;
    }

    private static (string RequestTab, string BottomTab, int ResponseTab) ResolveChannel(
        DiscoverChannel channel
    ) =>
        channel switch
        {
            DiscoverChannel.Comprehensive => ("8", "0", 8),
            DiscoverChannel.LiveDrama => ("38", "0", 38),
            DiscoverChannel.MotionComic => ("32", "0", 32),
            DiscoverChannel.Community => ("21", "0", 21),
            DiscoverChannel.Audiobook => ("5", "0", 5),
            DiscoverChannel.Novel => ("2", "0", 2),
            DiscoverChannel.Comic => ("9", "0", 9),
            _ => ("8", "0", 8),
        };

    private static string ResolveSelectedItems(DiscoverChannel channel, DramaType? subType)
    {
        if (channel != DiscoverChannel.Comprehensive)
        {
            return string.Empty;
        }

        return subType switch
        {
            null => "all",
            DramaType.LiveDrama => "playlet",
            DramaType.MotionComic => "motion_comic",
            DramaType.AiDrama => "ai_playlet",
            _ => "all",
        };
    }

    private static string EncodeCursor(DiscoverCellChangeState state)
    {
        string raw =
            $"{state.CellId}|{state.Offset}|{state.TabType}|{state.ShowType}|{state.ClientTemplate}|{state.SessionId}|{state.SelectedItems}";
        return Convert
            .ToBase64String(Encoding.UTF8.GetBytes(raw))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static DiscoverCellChangeState DecodeCursor(string cursor)
    {
        try
        {
            string padded = cursor.Replace('-', '+').Replace('_', '/');
            padded = (padded.Length % 4) switch
            {
                2 => padded + "==",
                3 => padded + "=",
                _ => padded,
            };
            string raw = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            string[] parts = raw.Split('|');
            return new DiscoverCellChangeState
            {
                CellId = parts[0],
                Offset = int.Parse(parts[1], CultureInfo.InvariantCulture),
                TabType = parts.Length > 2 ? parts[2] : string.Empty,
                ShowType = parts.Length > 3 ? parts[3] : string.Empty,
                ClientTemplate = parts.Length > 4 ? parts[4] : string.Empty,
                SessionId = parts.Length > 5 ? parts[5] : string.Empty,
                SelectedItems = parts.Length > 6 ? parts[6] : string.Empty,
            };
        }
        catch (Exception exception)
        {
            throw new ArgumentException("分页游标无效。", nameof(cursor), exception);
        }
    }

    private sealed record DiscoverCellChangeState
    {
        public string CellId { get; init; } = string.Empty;
        public string SessionId { get; init; } = string.Empty;
        public string ClientTemplate { get; init; } = string.Empty;
        public string ShowType { get; init; } = string.Empty;
        public string TabType { get; init; } = string.Empty;
        public string SelectedItems { get; init; } = string.Empty;
        public int Offset { get; init; }
    }
}
