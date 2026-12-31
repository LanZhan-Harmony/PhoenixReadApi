# PhoenixReadApi

[![NuGet Version](https://img.shields.io/nuget/v/PhoenixReadApi.svg?style=flat-square&color=blue)](https://www.nuget.org/packages/PhoenixReadApi)
[![NuGet Downloads](https://img.shields.io/nuget/dt/PhoenixReadApi.svg?style=flat-square&color=blue)](https://www.nuget.org/packages/PhoenixReadApi)
[![.NET](https://img.shields.io/badge/.NET-11.0-512BD4.svg?style=flat-square)](https://dotnet.microsoft.com/)
[![NativeAOT Ready](https://img.shields.io/badge/NativeAOT-Compatible-2ea44f.svg?style=flat-square)](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg?style=flat-square)](LICENSE)

`PhoenixReadApi` 是一个面向 .NET 11 的现代化、轻量级红果短剧（PhoenixRead）客户端类库。它封装了红果短剧服务端的核心能力，提供剧库浏览、短剧检索、多清晰度播放地址解析、CENC 媒体内容密钥提取、弹幕抓取、评论互动、书架与播放进度同步，以及开箱即用的登录会话持久化支持。

### 设计理念

- **极致性能与 NativeAOT 原生兼容**：内部 JSON 协议处理完全依赖 `System.Text.Json` 源代码生成（Source Generation），零动态反射，支持快速冷启动与单文件裁剪发布。
- **清晰稳定的领域模型**：向调用方暴露结构清晰的强类型模型，屏蔽多变的下层协议细节与冗余兼容字段。
- **高弹性与双通道容错**：内置 App 与 Web 双通道混合调度，支持只读操作的幂等重试，保障网络波动下的请求成功率。
- **灵活的生命周期管理**：原生支持外部 `HttpClient` 注入、代理配置以及桌面端/命令行场景下的跨会话凭据无感恢复。

---

## 目录

- [特性一览](#特性一览)
- [安装指南](#安装指南)
- [快速上手](#快速上手)
- [核心场景与代码示例](#核心场景与代码示例)
  - [1. 短剧分类、标签筛选与排行榜](#1-短剧分类标签筛选与排行榜)
  - [2. 短剧检索与智能联想](#2-短剧检索与智能联想)
  - [3. 剧集详情、批量信息与演职员署名](#3-剧集详情批量信息与演职员署名)
  - [4. 视频播放解析与 CENC 内容解密](#4-视频播放解析与-cenc-内容解密)
  - [5. 小说正文、漫画图片与有声听书解密](#5-小说正文漫画图片与有声听书解密)
  - [6. 弹幕抓取与评论互动](#6-弹幕抓取与评论互动)
  - [7. 书架、阅读历史与播放进度](#7-书架阅读历史与播放进度)
  - [8. 账号登录与会话持久化](#8-账号登录与会话持久化)
  - [9. 演职人员与用户主页、作品多 Tab 检索](#9-演职人员与用户主页作品多-tab-检索)
  - [10. 剧集追更与通知中心](#10-剧集追更与通知中心)
  - [11. 表情包与评论图片上传](#11-表情包与评论图片上传)
  - [12. 负反馈与不感兴趣推荐过滤](#12-负反馈与不感兴趣推荐过滤)
- [配置选项与依赖注入](#配置选项与依赖注入)
  - [PhoenixReadApiOptions 配置表](#phoenixreadapioptions-配置表)
  - [与 IHttpClientFactory 集成](#与-ihttpclientfactory-集成)
- [NativeAOT 与裁剪发布](#nativeaot-与裁剪发布)
- [异常处理体系](#异常处理体系)
- [免责声明与许可](#免责声明与许可)

---

## 特性一览

- 🎬 **短剧发现与检索**
  - 分类剧库（真人短剧、漫剧、AI 短剧）及题材标签树（热门、情节、主题、角色等）多维筛选；
  - 排行榜榜单（推荐榜、热播榜、新剧榜、热搜榜）及新剧日历浏览；
  - 关键词精准/模糊搜索、智能搜索联想、短剧推荐流与缺失季数自动补齐。
- 📺 **媒体播放解析**
  - 高画质视频播放直链解析与备选码率（720p / 1080p 等）列表；
  - 针对 CENC 加密媒体，自动提取 AES-128 内容解密密钥，便于播放内核或外部工具（如 FFmpeg）解密。
- 📖 **小说、漫画与有声听书**
  - 小说详情、全量章节目录浏览，以及单章/批量正文获取（自动解密并提取纯文本）；
  - 漫画详情、话次目录浏览，以及话次图片列表获取与图片自动下载解密；
  - 有声听书（真人讲书与 AI 智能朗读）播放地址与解密密钥解析、原文高亮时间轴及章节级在线/离线音色列表查询。
- 💬 **弹幕与社区互动**
  - 分集弹幕按毫秒时间窗口抓取、自动合并与去重；
  - 剧评与分集评论浏览（支持最热/最新排序）、多级嵌套回复树分页获取；
  - 支持发表评论、回复、评论点赞与删除等互动操作；
  - 评论表情包查询（热门与收藏表情包）、表情包收藏与取消、评论图片文件 Multipart 上传。
- 📚 **书架、追更与通知中心**
  - 短剧观看与阅读历史记录查询与删除；
  - 分集播放进度毫秒级上报与批量剧集进度查询；
  - 追剧收藏夹管理、新剧预约与追更日历；
  - 剧集更新追更提醒订阅与取消、追更短剧列表分页、短剧更新通知检查与通知中心未读消息管理。
- 👤 **创作者与演职人员主页**
  - 演职员署名解析（演员、导演、编剧、出品方及角色名）；
  - 演职人员/用户主页完整档案（角色标签、蓝V认证、红果号、关注数、粉丝数、获赞数、主页背景图与成就勋章）；
  - 作品多 Tab 分页查询（全部、剧作、预约、合集、剧评）及按最新/最热排序；
  - 动态发布记录、公开收藏与点赞列表。
- 🛡️ **负反馈与推荐过滤**
  - 长按负反馈选项面板配置拉取（“我不想看”、“内容问题”等）；
  - 提交不感兴趣反馈（按短剧、演员、分类等原因屏蔽过滤）。
- 🔐 **认证与多端会话**
  - 支持的国家/地区国际区号列表查询（中国大陆、香港、澳门、台湾及海外主要国家）；
  - 手机号短信验证码登录与网页扫码登录（二维码会话轮询）；
  - 登录会话与匿名设备快照（Device ID / Install ID）原子写入持久化，跨进程无缝续期。

---

## 安装指南

### .NET CLI

```bash
dotnet add package PhoenixReadApi
```

### Package Manager

```powershell
Install-Package PhoenixReadApi
```

### PackageReference

```xml
<PackageReference Include="PhoenixReadApi" Version="*" />
```

---

## 快速上手

以下示例演示如何创建客户端、检索短剧、获取分集列表并解析视频播放直链：

```csharp
using PhoenixReadApi;

// 1. 初始化客户端（默认自动管理底层 HttpClient）
using var client = new PhoenixReadApiClient();
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

// 2. 搜索短剧
SearchPage<Drama> search = await client.SearchDramasAsync("请君入我怀", cancellationToken: cts.Token);
Drama? drama = search.Items.FirstOrDefault();

if (drama is not null)
{
    Console.WriteLine($"找到短剧: 《{drama.Title}》 (总集数: {drama.EpisodeCount})");

    // 3. 获取剧集详情与分集列表
    DramaDetails details = await client.GetDramaDetailsAsync(drama.Id, cts.Token);
    Episode? firstEpisode = details.Episodes.FirstOrDefault();

    if (firstEpisode is not null)
    {
        Console.WriteLine($"第 {firstEpisode.Number} 集: {firstEpisode.Title}");

        // 4. 解析第一集的可播放媒体列表（按清晰度从高到低排序，首项为推荐最佳画质）
        IReadOnlyList<PlaybackMedia> medias = await client.ResolveDramaMediaAsync(drama.Id, firstEpisode, cts.Token);
        PlaybackMedia media = medias[0];
        Console.WriteLine($"播放直链: {media.Url}");
        Console.WriteLine($"媒体时长: {media.Duration}, 清晰度: {media.Definition} ({media.Codec})");

        // 若分集为 CENC 加密媒体，可取得对应的 AES-128 解密密钥
        if (!string.IsNullOrEmpty(media.DecryptionKey))
        {
            Console.WriteLine($"CENC 解密密钥: {media.DecryptionKey}");
        }
    }
}
```

---

## 核心场景与代码示例

### 1. 短剧分类、标签筛选与排行榜

#### 分类剧库与标签筛选

```csharp
// 浏览真人短剧剧库
IReadOnlyList<Drama> shortDramas = await client.GetCatalogAsync(
    CatalogCategory.LiveDrama,
    cancellationToken: cts.Token
);

// 获取全站题材分类标签树（例如：热门、情节、主题、角色等标签组）
IReadOnlyList<TagCategoryGroup> tagGroups = await client.GetTagCategoriesAsync(cts.Token);
foreach (TagCategoryGroup group in tagGroups)
{
    Console.WriteLine($"标签组: {group.Name}");
    foreach (TagCategoryItem item in group.Items.Take(5))
    {
        Console.WriteLine($"  - [{item.Id}] {item.Name}");
    }
}

// 根据标签 ID 分页检索短剧（例如筛选“都市日常”）
TagDramaPage page = await client.GetTagDramaPageAsync(
    tagItemId: "cate_261",
    sort: SortOrder.Hot, // 排序方式：最热 SortOrder.Hot，最新 SortOrder.Latest
    offset: 0,
    count: 12,
    cancellationToken: cts.Token
);

Console.WriteLine($"当前页返回 {page.Items.Count} 部短剧，是否还有更多: {page.HasMore}");
```

#### 榜单与上新日历

```csharp
// 获取待播新剧日历与可预约列表
ReservationPage upcoming = await client.GetUpcomingReservationsAsync(cancellationToken: cts.Token);
foreach (ReservationItem drama in upcoming.Items.Take(5))
{
    Console.WriteLine($"新剧: 《{drama.Title}》 (ID: {drama.DramaId}), 预约状态: {drama.IsActive}");
}

// 演员排行榜（名次、人气值、代表作品、排名升降）
ActorLeaderboardPage actorBoard = await client.GetActorLeaderboardAsync(offset: 0, cancellationToken: cts.Token);
foreach (ActorLeaderboardItem actor in actorBoard.Items.Take(5))
{
    Console.WriteLine($"TOP {actor.Position}: {actor.Name} ({actor.Popularity}) - 代表作: {actor.RepresentativeWork}");
}

// 小说排行榜（动态获取一级分类与二级榜单，支持男女切换与“换一换”）与漫画排行榜（推荐榜/男生榜/女生榜）
IReadOnlyList<NovelLeaderboardCategory> novelRankCategories = await client.GetNovelLeaderboardCategoriesAsync(cts.Token);
NovelLeaderboardPage novelBoard = await client.GetNovelLeaderboardAsync(
    categoryId: novelRankCategories[0].Id,
    boardId: novelRankCategories[0].Boards[0].Id,
    audience: AudienceChannel.Male,
    cancellationToken: cts.Token
);
// 经典排行榜（动态分类与二级榜单，不分男女频，返回 Novel）
IReadOnlyList<NovelLeaderboardCategory> classicRankCategories = await client.GetClassicLeaderboardCategoriesAsync(cts.Token);
NovelLeaderboardPage classicBoard = await client.GetClassicLeaderboardAsync(
    categoryId: classicRankCategories[0].Id,
    boardId: classicRankCategories[0].Boards[0].Id,
    cancellationToken: cts.Token
);
// 知识排行榜（动态分类与二级榜单，不分男女频，返回 Novel）
IReadOnlyList<NovelLeaderboardCategory> knowledgeRankCategories = await client.GetKnowledgeLeaderboardCategoriesAsync(cts.Token);
NovelLeaderboardPage knowledgeBoard = await client.GetKnowledgeLeaderboardAsync(
    categoryId: knowledgeRankCategories[0].Id,
    boardId: knowledgeRankCategories[0].Boards[0].Id,
    cancellationToken: cts.Token
);
IReadOnlyList<Comic> comicBoard = await client.GetComicLeaderboardAsync(
    ComicLeaderboardType.Recommend,
    cts.Token
);

// 首页发现频道流式瀑布流（11 个频道均有独立强类型方法）
DiscoverPage<ComprehensiveDiscoverItem> discover = await client.GetComprehensiveDiscoverPageAsync(
    type: DramaType.LiveDrama,
    cursor: null,
    cancellationToken: cts.Token
);
DiscoverPage<Novel> novelDiscover = await client.GetNovelDiscoverPageAsync(cancellationToken: cts.Token);
IReadOnlyList<ComicHotCategory> comicCategories = await client.GetComicDiscoverCategoriesAsync(cts.Token);
DiscoverPage<Comic> comicDiscover = await client.GetComicDiscoverPageAsync(comicCategories.FirstOrDefault()?.Id, cancellationToken: cts.Token);
DiscoverPage<CommunityDiscoverItem> communityDiscover = await client.GetCommunityDiscoverPageAsync(cancellationToken: cts.Token);
Console.WriteLine($"发现频道条目数: {discover.Items.Count}, 下一页游标: {discover.Cursor}");

// 短剧动态多维筛选面板与组合矩阵筛选
IReadOnlyList<ShortDramaFilterGroup> filterGroups = await client.GetShortDramaFilterPanelAsync(DramaType.LiveDrama, cts.Token);
ShortDramaFilterPage filterPage = await client.FilterShortDramasAsync(
    new ShortDramaFilterQuery
    {
        Type = DramaType.LiveDrama,
        Selections = new Dictionary<string, IReadOnlyList<string>> { ["category"] = ["战神"] },
        Offset = 0,
    },
    cts.Token
);

// 按日期指定查询上新日历（查看指定日期的已上线与即将上线作品）
DailyReleasePage dailyPage = await client.GetDailyReleasesAsync(targetDate: new DateOnly(2026, 11, 4), offset: 0, cancellationToken: cts.Token);
foreach (DailyReleaseItem item in dailyPage.Items)
{
    Console.WriteLine($"日历作品: 《{item.Drama.Title}》 - {item.Note} (上线: {item.IsOnline})");
}

// 新剧推荐专区（对应应用内今日上新/新剧专区，支持总榜/女频/男频受众筛选与流式遍历）
NewDramaRecommendationPage newDramas = await client.GetNewDramaRecommendationsAsync(
    channel: AudienceChannel.All,
    offset: 0,
    count: 18,
    cancellationToken: cts.Token
);
foreach (Drama drama in newDramas.Items)
{
    Console.WriteLine($"新剧推荐: 《{drama.Title}》, 集数: {drama.EpisodeCount}, 评分: {drama.Score}");
}

// 短剧排行榜（动态获取一级分类、二级榜单、三级互斥筛选面板与历史期数）
IReadOnlyList<ShortDramaLeaderboardCategory> rankCategories = await client.GetShortDramaLeaderboardCategoriesAsync(cts.Token);
ShortDramaLeaderboardCategory allCategory = rankCategories.First(c => c.Id == "all");
ShortDramaLeaderboardBoard hotPlayBoard = allCategory.Boards.First(b => b.Id == "ranklist_hot_play_sc");
ShortDramaLeaderboardPage rankBoard = await client.GetShortDramaLeaderboardAsync(
    categoryId: allCategory.Id,
    boardId: hotPlayBoard.Id,
    filterItemId: "gender_female",
    offset: 0,
    cancellationToken: cts.Token
);
Console.WriteLine($"榜单: {rankBoard.BoardTitle} (返回 {rankBoard.Items.Count} 部短剧)");
```

---

### 2. 短剧检索与智能联想

```csharp
// 实时搜索联想（适用于搜索框输入下拉提示）
IReadOnlyList<SearchSuggestion> suggestions = await client.GetSuggestionsAsync("战神", maxResults: 5, cts.Token);
foreach (SearchSuggestion suggestion in suggestions)
{
    Console.WriteLine($"建议词: {suggestion.Name} (类型: {suggestion.Type})");
}

// 1. 搜索剧集（仅返回普通短剧）
SearchPage<Drama> dramaSearch = await client.SearchDramasAsync("逆袭", cancellationToken: cts.Token);
Console.WriteLine($"短剧命中: {dramaSearch.Items.Count} 部 (总计: {dramaSearch.Total}, 是否受限: {dramaSearch.IsLimited})");

// 2. 搜索视频（返回视频合集 VideoAlbum 或独立短视频 ShortVideo 的 C# 15 原生 Union）
SearchPage<VideoSearchItem> videoSearch = await client.SearchVideosAsync("娇女诡爱畸恋", cancellationToken: cts.Token);
foreach (VideoSearchItem item in videoSearch.Items)
{
    switch (item)
    {
        case VideoAlbum album:
            VideoAlbumDetails albumDetail = await client.GetVideoAlbumDetailsAsync(album.Id, cts.Token);
            Console.WriteLine($"合集: 《{albumDetail.Album.Title}》 子视频数: {albumDetail.Videos.Count}");
            break;
        case ShortVideo shortVideo:
            IReadOnlyList<PlaybackMedia> shortMedias = await client.ResolveShortVideoMediaAsync(shortVideo, cts.Token);
            Console.WriteLine($"短视频: {shortVideo.Title} -> {shortMedias[0].Url}");
            break;
    }
}

// 3. 搜索书籍（返回小说 Novel、漫画 Comic 或有声听书 Audiobook 联合类型）
SearchPage<BookSearchItem> bookSearch = await client.SearchBooksAsync("逆袭", offset: 0, count: 10, cancellationToken: cts.Token);
foreach (BookSearchItem item in bookSearch.Items)
{
    switch (item.Value)
    {
        case Novel novel:
            Console.WriteLine($"小说: 《{novel.Title}》 作者: {novel.Author}");
            break;
        case Comic comic:
            Console.WriteLine($"漫画: 《{comic.Title}》 作者: {comic.Author}");
            break;
        case Audiobook audio:
            Console.WriteLine($"有声书: 《{audio.Title}》");
            break;
    }
}

// 4. 搜索明星演职人员
SearchPage<User> userSearch = await client.SearchUsersAsync("张", count: 5, cancellationToken: cts.Token);
foreach (User user in userSearch.Items)
{
    Console.WriteLine($"明星/演员: {user.Name} (ID: {user.Id}) - 简介: {user.Description}");
}

// 获取搜索框轮播提示词（滚动热搜词）
IReadOnlyList<string> cues = await client.GetSearchCuesAsync(cts.Token);
Console.WriteLine("轮播热词: " + string.Join(" / ", cues.Take(5)));

// 获取搜索看板热搜榜单与“猜你想搜”
HotSearch hotSearch = await client.GetHotSearchAsync(cts.Token);
foreach (HotSearchBoard board in hotSearch.Boards)
{
    Console.WriteLine($"热搜看板: {board.Title}");
    foreach (HotSearchItem item in board.Items.Take(3))
    {
        Console.WriteLine($"  - {item.Title} [{item.CardTips}]");
    }
}

// 获取指定题材推荐流（支持基于上一页游标与已展示 ID 集合去重）
RecommendationPage recommendations = await client.GetRecommendationsAsync(
    type: DramaType.LiveDrama,
    offset: 0,
    cancellationToken: cts.Token
);
```

---

### 3. 剧集详情、批量信息与演职员署名

```csharp
// 获取剧集元数据及全部分集列表
DramaDetails details = await client.GetDramaDetailsAsync("74123456789", cts.Token);

// 演职员署名信息（演员、导演、编剧、出品方及出演角色）
foreach (DramaCredit credit in details.Drama.Credits)
{
    string roles = string.Join(", ", credit.Roles.Select(r => $"{r.Type}: {r.CharacterName}"));
    Console.WriteLine($"演职员: {credit.User.Name} ({roles})");

    // 支持直接根据署名对象或用户 ID 查询演职员主页
    UserProfile profile = await client.GetUserProfileAsync(credit, cts.Token);
    Console.WriteLine($"  主页作品数: {profile.Works.Count}");
}

// 多季短剧季数聚合（自动获取多季短剧的所有季）
IReadOnlyList<DramaSeason> seasons = await client.GetDramaSeasonsAsync("74123456789", cts.Token);
foreach (DramaSeason season in seasons)
{
    Console.WriteLine($"  - 第 {season.Index} 季: 《{season.Title}》 ({season.EpisodeCount}集)");
}

// 详情页“相关作品”（同系列其他季、同 IP 短剧或原著小说）与“猜你喜欢”信息流
IReadOnlyList<RelatedWorkItem> relatedWorks = await client.GetDramaRelatedWorksAsync("74123456789", cts.Token);
foreach (RelatedWorkItem work in relatedWorks)
{
    if (work.Value is Drama drama)
    {
        Console.WriteLine($"  - 相关短剧: 《{drama.Title}》 评分: {drama.Score}");
    }
    else if (work.Value is Novel novel)
    {
        Console.WriteLine($"  - 原著小说: 《{novel.Title}》 作者: {novel.Author}");
    }
}

RecommendationFeedPage guessPage = await client.GetDramaGuessYouLikeAsync("74123456789", cancellationToken: cts.Token);
Console.WriteLine($"猜你喜欢返回 {guessPage.Items.Count} 条，HasMore: {guessPage.HasMore}");

// 单剧或合集播放完毕后的系列/相关推荐
Drama? nextDrama = await client.GetPlaybackEndRecommendationAsync("74123456789", isVideoAlbum: false, cts.Token);

// 批量获取多部剧集完整详情及分集列表（单次最多 50 部）
IReadOnlyList<DramaDetails> batchDramas = await client.GetBatchDramaDetailsAsync(
    ["74123456789", "74987654321"],
    cts.Token
);
```

---

### 4. 视频播放解析与 CENC 内容解密

```csharp
// 解析指定分集的可播放媒体列表（按画质综合得分从高到低排序）
IReadOnlyList<PlaybackMedia> medias = await client.ResolveDramaMediaAsync(
    dramaId: details.Drama.Id,
    videoId: details.Episodes[0].VideoId,
    cancellationToken: cts.Token
);

// 首个条目即为推荐的最佳画质
PlaybackMedia media = medias[0];
Console.WriteLine($"主播放地址: {media.Url}");
Console.WriteLine($"必要 Referer: {media.Referer}");
Console.WriteLine($"清晰度: {media.Definition} ({media.QualityName}), 编码: {media.Codec}");
Console.WriteLine($"视频时长: {media.Duration}");

// 遍历全部可用清晰度版本（每个条目均自包含完整的播放直链与解密密钥）
foreach (PlaybackMedia variant in medias)
{
    Console.WriteLine($"  [{variant.Definition}] 编码: {variant.Codec}, 码率: {variant.Bitrate}b/s, 地址: {variant.Url}");
}

// 若视频采用 CENC 加密，DecryptionKey 包含 16 字节十六进制 AES-128 解密密钥
// 可直接用于 FFmpeg 等播放/转码工具：
if (!string.IsNullOrEmpty(media.DecryptionKey))
{
    Console.WriteLine($"CENC 解密密钥: {media.DecryptionKey}");
    // 对应 FFmpeg 命令行示例：
    // ffmpeg -decryption_key <media.DecryptionKey> -headers "Referer: <media.Referer>" -i "<media.Url>" output.mp4
}
```

---

### 5. 小说正文、漫画图片与有声听书解密

客户端内置了小说、漫画与有声听书的完整读取与解密流程（完整可运行示例见 `PhoenixReadApi.Sample` 下的 `SampleNovelDemo.cs`、`SampleComicDemo.cs`、`SampleAudiobookDemo.cs`）：

```csharp
// 1. 小说：搜索 → 详情 → 单章/批量正文解密（自动完成 V1 密钥协商与 AES-128-CBC + GZip 解压）
SearchPage<BookSearchItem> novelSearch = await client.SearchBooksAsync("关于南朝贵公子是我冒充的这回事", cancellationToken: cts.Token);
if (novelSearch.Items.Select(static x => x.Value as Novel).OfType<Novel>().FirstOrDefault() is { } matchedNovel)
{
    NovelDetails novelDetails = await client.GetNovelDetailsAsync(matchedNovel.Id, cts.Token);
    NovelPage sameAuthor = await client.GetNovelSameAuthorNovelsAsync(matchedNovel.Id, cancellationToken: cts.Token);
    NovelPage sameCopyrightOwner = await client.GetNovelSameCopyrightOwnerNovelsAsync(matchedNovel.Id, cancellationToken: cts.Token);
    IReadOnlyList<Novel> relatedNovels = await client.GetNovelRelatedNovelsAsync(matchedNovel.Id, cts.Token);
    IReadOnlyList<NovelAdaptationItem> adaptations = await client.GetNovelAdaptationsAsync(matchedNovel.Id, cts.Token);
    NovelChapterContent firstChapter = await client.GetNovelChapterContentAsync(novelDetails.Novel.Id, novelDetails.Chapters[0], cts.Token);
    Console.WriteLine($"首章《{firstChapter.Title}》（{firstChapter.Content.Length} 字）");

    // 批量获取后续章节（单批最多 20 章，跳过缺失或业务失败项并保持输入顺序）
    IReadOnlyList<NovelChapterContent> batch = await client.GetBatchNovelChapterContentsAsync(
        novelDetails.Novel.Id,
        novelDetails.Chapters.Skip(1).Take(3),
        cts.Token
    );
}

// 2. 漫画：搜索 → 详情 → 话次图片列表解密 → 下载并自动执行 AES-256-GCM 解密（不会向 CDN 发送 Cookie/Token）
SearchPage<BookSearchItem> comicSearch = await client.SearchBooksAsync("叛逆小厨娘", cancellationToken: cts.Token);
if (comicSearch.Items.Select(static x => x.Value as Comic).OfType<Comic>().FirstOrDefault() is { } matchedComic)
{
    ComicDetails comicDetails = await client.GetComicDetailsAsync(matchedComic.Id, cts.Token);
    ComicChapterContent chapter = await client.GetComicChapterContentAsync(comicDetails.Comic.Id, comicDetails.Chapters[0], cts.Token);
    if (chapter.Images.Count > 0)
    {
        byte[] imageBytes = await client.DownloadComicImageAsync(chapter, chapter.Images[0], cts.Token);
        await File.WriteAllBytesAsync("page_001.jpg", imageBytes, cts.Token);
    }
}

// 3. 有声听书：真人讲书传 toneId = 0（无时间轴），AI 智能朗读传原著小说 ID 与正整数 toneId
SearchPage<Audiobook> audioSearch = await client.SearchAudiobooksAsync("请君入我怀", cancellationToken: cts.Token);
if (audioSearch.Items.FirstOrDefault() is { } matchedAudio)
{
    AudiobookDetails audioDetails = await client.GetAudiobookDetailsAsync(matchedAudio.Id, cts.Token);
    AudiobookRecommendations audioRecs = await client.GetAudiobookRecommendationsAsync(matchedAudio.Id, cts.Token);
    int toneId = audioDetails.Audiobook.ToneIds.FirstOrDefault();

    // 解析播放直链与 CENC AES-128 解密密钥（支持 mp4/opus、m4a/aac）
    AudiobookMedia media = await client.ResolveAudiobookMediaAsync(audioDetails.Audiobook.Id, audioDetails.Chapters[0], toneId, cts.Token);
    // 获取原文高亮时间轴（标题哨兵段落索引 10000 自动标记为 IsTitle = true；真人讲书返回空列表）
    IReadOnlyList<AudiobookTimepoint> timepoints = await client.GetAudiobookTimepointsAsync(audioDetails.Audiobook.Id, audioDetails.Chapters[0], toneId, cts.Token);
    // 批量获取章节级在线/离线 TTS 音色列表（含名称、性别倾向与时长）
    IReadOnlyList<AudiobookChapterTones> tones = await client.GetBatchAudiobookTonesAsync(audioDetails.Chapters.Take(2).Select(static c => c.Id), cts.Token);
}
```

> **提示**：
> - 服务端对紧贴连发的 `/reading/reader/batch_full/v` 请求可能静默截断返回条数，建议适当增加间隔或合并为单批（最多 20 章/话）。
> - 请勿将 `ComicChapterContent.EncryptionKey`、`AudiobookMedia.DecryptionKey` 或 `PlaybackMedia.DecryptionKey` 写入日志或异常消息；调用 `client.Logout()` 会同步擦除内存中的内容密钥。
> - 听书的“边听边读”原文可直接复用 `GetNovelChapterContentAsync` 获取；真人讲书切换 AI 朗读时可通过 `Audiobook.SourceNovelId` 获取原著小说 ID。

---

### 6. 弹幕抓取与评论互动

#### 抓取分集弹幕

```csharp
string dramaId = "74123456789";
string videoId = "74987654321";

// 抓取视频指定时间窗口内的弹幕（毫秒单位；例如获取前 10 分钟弹幕）
DanmakuPage danmaku = await client.GetDramaEpisodeDanmakuAsync(
    dramaId,
    videoId,
    startOffsetMs: 0,
    durationMs: 600_000,
    cancellationToken: cts.Token
);

Console.WriteLine($"获取到弹幕: {danmaku.Items.Count} 条 (服务端报告总量: {danmaku.Total})");
foreach (DanmakuItem item in danmaku.Items.Take(5))
{
    Console.WriteLine($"[{item.OffsetMs}ms] {item.Text}");
}
```

#### 剧评与分集评论

```csharp
// 分页获取剧评（支持最热/最新排序）
DramaReviewPage reviews = await client.GetDramaReviewsAsync(
    dramaId,
    count: 10,
    sort: SortOrder.Hot,
    cancellationToken: cts.Token
);

// 使用 CommentTarget 统一获取分集、短视频或图文帖子的评论
CommentTarget episodeTarget = CommentTarget.FromEpisode(dramaId, videoId);
CommentPage episodeComments = await client.GetCommentsAsync(
    episodeTarget,
    count: 10,
    sort: SortOrder.Hot,
    cancellationToken: cts.Token
);

// 获取某条评论或剧评的二级回复
if (reviews.Items.FirstOrDefault() is { } topComment && topComment.ReplyCount > 0)
{
    CommentReplyPage replies = await client.GetCommentRepliesAsync(
        CommentTarget.FromDramaReview(dramaId),
        topComment.Id,
        count: 10,
        cancellationToken: cts.Token
    );
    Console.WriteLine($"评论《{topComment.Text}》共有 {replies.Items.Count} 条回复，附图数：{topComment.Images.Count}");
}

// 互动操作（需在登录状态下调用，支持分集、剧评、短视频与图文帖子）
await client.SendCommentAsync(episodeTarget, "剧情太紧凑了！", cts.Token);
if (reviews.Items.FirstOrDefault() is { } firstReview)
{
    await client.SetCommentLikeAsync(CommentTarget.FromDramaReview(dramaId), firstReview.Id, active: true, cts.Token);
}
```

---

### 7. 书架、阅读历史与播放进度

```csharp
// 查询个人短剧观看历史（另有 GetVideoAlbumHistoryAsync / GetShortVideoHistoryAsync / GetPostHistoryAsync / GetBookHistoryAsync / GetAudiobookHistoryAsync）
HistoryPage<Drama> history = await client.GetDramaHistoryAsync(cancellationToken: cts.Token);

// 上报粗粒度阅读/观看历史（支持短剧、合集、短视频、图文、小说、有声书）
await client.ReportHistoryAsync(
    HistoryUpdate.FromDrama(dramaId, videoId, episodeNumber: 1, currentPositionMs: 45_000, accumulatedPlayTimeMs: 45_000),
    cts.Token
);

// 上报细粒度阅读/播放进度（支持小说段落、有声书章节、短剧、合集、短视频）
await client.ReportProgressAsync(
    ProgressUpdate.FromDrama(dramaId, videoId, currentPositionMs: 45_000, accumulatedPlayTimeMs: 120_000),
    cts.Token
);

// 收藏或取消收藏（通过 FavoriteTarget 统一支持短剧、合集、短视频、图文、有声书与小说）
await client.SetFavoriteAsync(FavoriteTarget.FromDrama(dramaId, videoId), active: true, cancellationToken: cts.Token);

// 点赞或取消点赞（另有 SetShortVideoLikeAsync / SetPostLikeAsync）
await client.SetDramaEpisodeLikeAsync(dramaId, videoId, active: true, cancellationToken: cts.Token);

// 分别查询各类型的收藏列表
IReadOnlyList<Drama> dramaFavorites = await client.GetDramaFavoritesAsync(cts.Token);
IReadOnlyList<VideoAlbum> albumFavorites = await client.GetVideoAlbumFavoritesAsync(cts.Token);
IReadOnlyList<ShortVideo> shortVideoFavorites = await client.GetShortVideoFavoritesAsync(cts.Token);
IReadOnlyList<Novel> novelFavorites = await client.GetNovelFavoritesAsync(cts.Token);
IReadOnlyList<Audiobook> audiobookFavorites = await client.GetAudiobookFavoritesAsync(cts.Token);
PostFavoritePage postFavorites = await client.GetPostFavoritesAsync(count: 20, cancellationToken: cts.Token);
```

---

### 8. 账号登录与会话持久化

`PhoenixReadApi` 提供两种登录方式：网页扫码登录与手机短信验证码登录。

#### 方式一：网页扫码登录（推荐用于桌面应用/命令行工具）

```csharp
// 1. 发起扫码会话，获取二维码图片与轮询凭证
QrCodeLoginSession qrSession = await client.CreateQrCodeLoginAsync(cts.Token);

// qrSession.QrCodeBase64 为二维码图片的 Base64 编码，qrSession.QrCodeImageBytes 为图片原始字节
Console.WriteLine($"请使用红果短剧 App 扫码（有效时间: {qrSession.ExpiresInSeconds} 秒）");

// 2. 轮询扫码状态
while (!cts.Token.IsCancellationRequested)
{
    await Task.Delay(2000, cts.Token);
    QrCodeCheckResult status = await client.CheckQrCodeStatusAsync(qrSession.Token, cts.Token);

    if (status.Status == QrCodeLoginStatus.Confirmed)
    {
        Console.WriteLine($"登录成功！欢迎: {status.User?.Name}");
        break;
    }

    if (status.Status == QrCodeLoginStatus.Expired || status.Status == QrCodeLoginStatus.Failed)
    {
        Console.WriteLine($"扫码已失效或取消: {status.Status}");
        break;
    }
}
```

#### 方式二：手机短信验证码登录

```csharp
// 0. 可选：获取支持的国家或地区国际区号列表
IReadOnlyList<LoginRegion> regions = client.GetLoginRegions();

// 1. 发送短信验证码
VerificationCodeResult verifyResult = await client.SendVerificationCodeAsync("13800000000", cts.Token);
Console.WriteLine($"验证码已发送至 {verifyResult.MaskedPhone}，重发等待: {verifyResult.RetryAfterSeconds}s");

// 2. 使用收到的验证码登录
AuthenticatedUser user = await client.LoginAsync("13800000000", "123456", cts.Token);
Console.WriteLine($"登录成功: {user.Name} (ID: {user.Id})");
```

#### 会话持久化与匿名设备快照

在客户端配置中指定 `AuthenticationStateFilePath`，成功登录后会话将以原子方式持久化到本地文件。下次应用重启时，客户端会自动读取并恢复 Cookie 与 Passport 凭证。

若无需登录但希望在多次运行间维持相同的设备指纹与未登录观看进度，可配置 `AnonymousStateFilePath`（二者互斥）：

```csharp
var options = new PhoenixReadApiOptions
{
    // 配置文件持久化路径（文件内包含认证凭据，请妥善保护文件系统访问权限）
    AuthenticationStateFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MyApp", "session.json"
    )
};

using var client = new PhoenixReadApiClient(options);

// 启动时校验已恢复会话在服务端的有效性
bool isSessionValid = await client.ValidateSessionAsync(cts.Token);
if (isSessionValid)
{
    AuthenticatedUser user = await client.GetCurrentUserInfoAsync(cts.Token);
    Console.WriteLine($"已自动恢复登录身份: {user.Name} (VIP: {user.IsVip})");
}

// 退出登录：清空内存凭据并安全删除本地会话文件
client.Logout();

// 若遇到服务端匿名频控限制，可主动重置匿名设备并重新执行安全加密注册
await client.ResetDeviceAsync(cts.Token);
```

---

### 9. 演职人员与用户主页、作品多 Tab 检索

红果短剧为演职人员和创作者提供了专业的主页展示，包括角色标签、蓝V认证、红果号、粉丝/关注/获赞统计、荣誉勋章以及专属作品聚合：

```csharp
// 查询指定演员/用户主页完整信息（例如知名短剧演员）
UserProfile profile = await client.GetUserProfileAsync("3974078057440443", cts.Token);

Console.WriteLine($"昵称: {profile.User.Name}");
Console.WriteLine($"主创角色: {string.Join(" | ", profile.CreatorRoles)}"); // 如 "男演员 | 导演"
Console.WriteLine($"红果号: {profile.HongguoId}");
Console.WriteLine($"蓝V认证: {profile.IsVerified}");
Console.WriteLine($"粉丝数: {profile.FollowerCount}, 获赞数: {profile.LikeCount}");
Console.WriteLine($"主页背景图: {profile.BackgroundCoverUrl}");

// 演职人员专属作品列表（首屏已自动拉取）
foreach (Drama work in profile.Works)
{
    Console.WriteLine($"  - 作品: 《{work.Title}》 集数: {work.EpisodeCount}, 热度: {work.Heat}");
}

// 独立作品分页查询：支持按最新/最热排序，以及子分类（全部、剧作、预约、合集、剧评）
UserWorkPage worksPage = await client.GetUserWorksAsync(
    "3974078057440443",
    new UserWorksQuery
    {
        SubTab = UserWorkSubTab.All,
        Sort = SortOrder.Hot,
        Count = 20
    },
    cts.Token
);
Console.WriteLine($"作品总数: {worksPage.Total}, 当前页条数: {worksPage.Items.Count}");

// 获取粉丝列表（支持隐私保护感知）
UserRelationPage followers = await client.GetUserFollowersAsync("3974078057440443", count: 20, cancellationToken: cts.Token);
Console.WriteLine($"隐私保护: {followers.IsPrivacyProtected}, 粉丝条数: {followers.Items.Count}");
foreach (UserRelationItem item in followers.Items)
{
    Console.WriteLine($"  - 粉丝: {item.User.Name} (蓝V: {item.IsVerified}, 主创: {item.IsCreator})");
}

// 获取关注人员列表
UserRelationPage followings = await client.GetUserFollowingsAsync("3974078057440443", count: 20, cancellationToken: cts.Token);
Console.WriteLine($"隐私保护: {followings.IsPrivacyProtected}, 关注人数: {followings.Items.Count}");
foreach (UserRelationItem item in followings.Items)
{
    Console.WriteLine($"  - 关注: {item.User.Name} (关系类型: {(item.IsFollowing ? "已关注" : "未关注")})");
}

// 获取演职人员/创作者红果圈（混合流包含短视频与图文帖子）
CirclePage circle = await client.GetUserCircleAsync("3798146916562768", count: 18, cancellationToken: cts.Token);
Console.WriteLine($"红果圈条数: {circle.Items.Count}, HasMore: {circle.HasMore}");
foreach (CircleItem item in circle.Items)
{
    switch (item)
    {
        case Post circlePost:
            Console.WriteLine($"  - [图文] {circlePost.Title} (点赞: {circlePost.LikeCount}, 评论: {circlePost.CommentCount})");
            break;
        case ShortVideo shortVideo:
            Console.WriteLine($"  - [短视频] {shortVideo.Title} (点赞: {shortVideo.LikeCount})");
            break;
    }
}

// 获取图文帖子正文详情（含高清图集与 #话题）与评论
Post post = await client.GetPostDetailsAsync("7699803166862688830", cts.Token);
Console.WriteLine($"图文正文: {post.Text}, 配图数: {post.Images.Count}, 话题: {string.Join(", ", post.Topics)}");
CommentPage postComments = await client.GetCommentsAsync(CommentTarget.FromPost("7699803166862688830"), count: 20, cancellationToken: cts.Token);

// 获取独立短视频或合集子视频详情、播放链接与评论
ShortVideo video = await client.GetShortVideoDetailsAsync("7696233443998305342", cts.Token);
IReadOnlyList<PlaybackMedia> videoMedias = await client.ResolveShortVideoMediaAsync(video, cts.Token);
Console.WriteLine($"视频标题: {video.Title}, 时长: {video.Duration.TotalSeconds}秒, 首选播放链接: {videoMedias[0].Url}");
CommentPage videoComments = await client.GetCommentsAsync(CommentTarget.FromShortVideo("7696233443998305342"), count: 20, cancellationToken: cts.Token);
```

---

### 10. 剧集追更与通知中心

```csharp
// 开启某部短剧的追更提醒
await client.SetFollowUpdateAsync(dramaId: "7699833115866303550", follow: true, cancellationToken: cts.Token);

// 检查是否已开启追更
bool isFollowing = await client.IsFollowingUpdateAsync("7699833115866303550", cts.Token);

// 分页拉取当前追更短剧列表（包含已更新总集数、观看进度与更新频例文案）
FollowUpdatePage followPage = await client.GetFollowUpdatesAsync(cursor: "", count: 20, cancellationToken: cts.Token);
foreach (FollowUpdateItem item in followPage.Items)
{
    Console.WriteLine($"追更剧: 《{item.Title}》, 总集数: {item.EpisodeCount}, 状态: {item.UpdateFrequency}");
}

// 检查追更短剧的新更新通知
IReadOnlyList<NoticeItem> newNotices = await client.CheckNoticesAsync(cts.Token);

// 查询通知中心全量通知与未读统计
NoticePage notices = await client.GetNoticesAsync(cts.Token);
Console.WriteLine($"未读通知数: {notices.UnreadCount}");

// 标记已读与清空通知
await client.MarkNoticesReadAsync(notices.Items.Select(n => n.Id).ToList(), cts.Token);
await client.ClearNoticesAsync(cts.Token);
```

---

### 11. 表情包与评论图片上传

```csharp
// 获取评论表情包列表（isCollected: false 为热门表情包，true 为用户已收藏表情包）
EmoticonPage emoticons = await client.GetEmoticonsAsync(isFavorited: false, offset: 0, count: 20, cancellationToken: cts.Token);
foreach (CommentImage emo in emoticons.Items)
{
    Console.WriteLine($"表情 ID: {emo.Id}, 图片: {emo.Url} ({emo.Width}x{emo.Height})");
}

// 收藏表情包
await client.SetEmoticonFavoriteAsync(
    imageId: emoticons.Items[0].Id,
    active: true,
    imageUrl: emoticons.Items[0].Url,
    imageWidth: emoticons.Items[0].Width,
    imageHeight: emoticons.Items[0].Height,
    cancellationToken: cts.Token
);

// 评论配图上传（使用标准 Multipart 协议直接上传本地图片流）
using var fileStream = File.OpenRead("photo.jpg");
UploadedImage uploaded = await client.UploadPictureAsync(fileStream, "photo.jpg", "image/jpeg", cts.Token);
Console.WriteLine($"图片上传成功，ImageId: {uploaded.ImageId}, WebUri: {uploaded.WebUri}");
```

---

### 12. 负反馈与不感兴趣推荐过滤

```csharp
// 获取客户端负反馈长按选项卡（卡片类型 2 为短剧负反馈）
DislikePanel panel = await client.GetDislikePanelAsync(cardType: 2, cancellationToken: cts.Token);
foreach (DislikeGroup group in panel.Groups)
{
    Console.WriteLine($"分组: {group.Title}");
    foreach (DislikeOption opt in group.Options)
    {
        Console.WriteLine($"  - [{opt.Id}] {opt.Text} (Head: {opt.Head})");
    }
}

// 提交不感兴趣反馈（按演员、分类或剧集屏蔽）
DislikeOption chosenOption = panel.Groups[0].Options[0];
bool success = await client.SubmitDislikeAsync(
    dramaId: "7699833115866303550",
    videoId: "7699833115866303551",
    recommendInfo: "",
    option: chosenOption,
    cancellationToken: cts.Token
);
```

---

## 配置选项与依赖注入

### PhoenixReadApiOptions 配置表

| 配置项                        | 类型       | 默认值          | 说明                                                           |
| :---------------------------- | :--------- | :-------------- | :------------------------------------------------------------- |
| `WebBaseUri`                  | `Uri`      | `https://hongguoduanju.com/` | 网页端服务基础地址（用于 Web 兜底及扫码登录） |
| `AppBaseUri`                  | `Uri`      | `https://api5-normal-sinfonlinea.fqnovel.com/` | 移动端主要数据接口服务基础地址 |
| `AuthenticationBaseUri`       | `Uri`      | `https://api5-normal-hl.fqnovel.com/` | Passport 认证服务基础地址（仅用于短信验证码登录链路） |
| `RequestTimeout`              | `TimeSpan` | `20s`           | 单次 HTTP 请求的整体截止时间（包含响应体读取）                 |
| `RetryCount`                  | `int`      | `2`             | 只读请求遇到临时错误时的最大尝试次数（非幂等写操作不自动重试） |
| `MaxResponseBytes`            | `int`      | `8 MB`          | 常规接口允许接收的最大响应体大小，避免异常数据占用过多内存     |
| `EnableWebFallback`           | `bool`     | `true`          | 当主要 App 接口请求异常时，是否自动尝试 Web 网页接口进行兜底   |
| `CompleteSearchSeasons`       | `bool`     | `true`          | 短剧搜索时是否自动分析并补齐缺失的季数数据                     |
| `MaxPagesPerCategory`         | `int`      | `50`            | 单个分类剧库请求时最多检索的页数上限                           |
| `AuthenticationStateFilePath` | `string?`  | `null`          | 登录会话本地持久化快照路径（与匿名路径互斥）                   |
| `AnonymousStateFilePath`      | `string?`  | `null`          | 匿名设备会话本地持久化快照路径（与登录路径互斥）               |
| `DeviceId`                    | `string?`  | 自动生成        | 自定义或固定设备标识（纯数字字符串）                           |
| `InstallId`                   | `string?`  | 自动生成        | 自定义或固定安装标识（纯数字字符串）                           |
| `UserAgent`                   | `string`   | 预设 Android UA | 发送请求时使用的 User-Agent 请求头                             |

### 与 IHttpClientFactory 集成

在 ASP.NET Core 或依赖注入容器中，推荐将 `PhoenixReadApiClient` 注册为 Typed Client，复用全局连接池并配置网络代理：

```csharp
// Program.cs
builder.Services.AddHttpClient<PhoenixReadApiClient>((sp, httpClient) =>
{
    // 配置全局超时或自定义标头
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(15),
    // 如有需要可在此处配置代理服务器：
    // Proxy = new WebProxy("http://127.0.0.1:8888")
});

builder.Services.AddSingleton(new PhoenixReadApiOptions
{
    RequestTimeout = TimeSpan.FromSeconds(15),
    RetryCount = 3
});
```

---

## NativeAOT 与裁剪发布

`PhoenixReadApi` 在设计之初即全面遵循 NativeAOT 与无修剪警告（Trim-compatible）规范：

- **内部零反射**：库内部对服务端所有 JSON 报文的解析和序列化全部由 Source Generator（`JsonSerializerContext`）在编译阶段预生成；
- **公开模型序列化指南**：若消费端应用自身开启了 NativeAOT，并且需要将本库的公开模型（如 `Drama`、`DramaDetails`、`PlaybackMedia` 等）序列化为 JSON 输出，只需在应用自有的 `JsonSerializerContext` 中登记相关类型：

```csharp
using System.Text.Json.Serialization;
using PhoenixReadApi;

[JsonSerializable(typeof(Drama))]
[JsonSerializable(typeof(DramaDetails))]
[JsonSerializable(typeof(PlaybackMedia))]
[JsonSerializable(typeof(IReadOnlyList<Drama>))]
internal partial class AppJsonSerializerContext : JsonSerializerContext
{
}
```

---

## 异常处理体系

本库中所有由网络通信、协议反序列化、业务拒绝引起的异常均继承自 `PhoenixReadApiException`：

```text
PhoenixReadApiException
├── PhoenixReadApiTransportException       # 底层网络传输与连接建立异常
├── PhoenixReadApiHttpException            # HTTP 状态码非成功异常 (4xx, 5xx)
├── PhoenixReadApiResponseException         # 响应结构不符合业务协议要求
├── PhoenixReadApiDeserializationException   # JSON 报文反序列化失败
├── PhoenixReadApiProviderException        # 服务端返回明确业务错误码
│   └── PhoenixReadApiAuthenticationException # 登录态失效或设备认证被拒绝
├── PhoenixReadApiMediaException           # 媒体流直链或解密密钥解析失败
└── PhoenixReadApiFallbackException        # App 与 Web 双通道兜底均宣告失败
```

### 异常属性与处理示例

```csharp
try
{
    DramaDetails details = await client.GetDramaDetailsAsync("invalid_id", cts.Token);
}
catch (PhoenixReadApiAuthenticationException ex)
{
    // 身份认证失效或触发风控，需引导重新登录
    Console.WriteLine($"认证失败: {ex.Message}, 业务错误码: {ex.ProviderCode}");
}
catch (PhoenixReadApiException ex)
{
    Console.WriteLine($"操作 [{ex.Operation}] 执行失败:");
    Console.WriteLine($"  请求地址: {ex.RequestUri}");
    Console.WriteLine($"  HTTP 状态码: {ex.StatusCode}");
    Console.WriteLine($"  业务错误码: {ex.ProviderCode}");
    Console.WriteLine($"  是否可安全重试: {ex.IsTransient}");
}
```

---

## 免责声明与许可

- **免责声明**：本项目为非官方的开源短剧 API 客户端，仅供个人学习、技术研究与自动化测试使用。接口协议可能随官方服务端升级而调整。使用本库时请自觉遵守红果短剧及字节跳动相关服务协议与法律法规，请勿用于非法用途或商业竞争。
- **开源协议**：本项目基于 [MIT License](LICENSE) 许可开源。
