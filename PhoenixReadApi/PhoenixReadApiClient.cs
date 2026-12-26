using System.Net;
using PhoenixReadApi.Internal.Features.Audiobook;
using PhoenixReadApi.Internal.Features.Authentication;
using PhoenixReadApi.Internal.Features.Book;
using PhoenixReadApi.Internal.Features.Catalog;
using PhoenixReadApi.Internal.Features.Circle;
using PhoenixReadApi.Internal.Features.Comment;
using PhoenixReadApi.Internal.Features.Danmaku;
using PhoenixReadApi.Internal.Features.Discover;
using PhoenixReadApi.Internal.Features.Drama;
using PhoenixReadApi.Internal.Features.Follow;
using PhoenixReadApi.Internal.Features.Interaction;
using PhoenixReadApi.Internal.Features.Leaderboard;
using PhoenixReadApi.Internal.Features.Library;
using PhoenixReadApi.Internal.Features.Notification;
using PhoenixReadApi.Internal.Features.Playback;
using PhoenixReadApi.Internal.Features.Post;
using PhoenixReadApi.Internal.Features.Search;
using PhoenixReadApi.Internal.Features.Share;
using PhoenixReadApi.Internal.Features.ShortVideo;
using PhoenixReadApi.Internal.Features.User;
using PhoenixReadApi.Internal.Features.VideoAlbum;
using PhoenixReadApi.Internal.Infrastructure.Runtime;

namespace PhoenixReadApi;

/// <summary>
/// PhoenixReadApi 的公共客户端入口。
/// </summary>
/// <remarks>
/// 客户端负责管理请求生命周期，并提供剧库、详情、搜索、推荐、播放、弹幕、评论和账号主页功能。
/// 默认构造函数会创建并拥有一个 <see cref="HttpClient"/>；如果应用已经配置了代理、Cookie
/// 或自定义消息处理器，请使用注入 <see cref="HttpClient"/> 的构造函数。客户端使用完毕后应调用
/// <see cref="Dispose"/>，或者使用 using 声明。
/// </remarks>
public sealed partial class PhoenixReadApiClient : IDisposable
{
    private readonly CatalogService _catalog;
    private readonly DramaService _drama;
    private readonly SearchService _search;
    private readonly PlaybackService _playback;
    private readonly DanmakuService _danmaku;
    private readonly CommentService _comment;
    private readonly CircleService _circle;
    private readonly UserService _user;
    private readonly HistoryService _history;
    private readonly FavoriteService _favorite;
    private readonly LikeService _like;
    private readonly FollowService _follow;
    private readonly ReservationService _reservation;
    private readonly ShareService _share;
    private readonly AuthenticationService _authentication;
    private readonly DiscoverService _discover;
    private readonly LeaderboardService _leaderboard;
    private readonly ShortDramaFilterService _shortDramaFilter;
    private readonly DailyReleaseService _dailyRelease;
    private readonly NovelCategoryService _novelCategory;
    private readonly BookService _book;
    private readonly AudiobookService _audiobook;
    private readonly BookChapterContentService _bookChapterContent;

    internal PhoenixReadClientRuntime Runtime { get; }
    private readonly NotificationService _notification;
    private readonly EmoticonService _emoticon;
    private readonly InteractionService _interaction;
    private readonly ShortVideoService _shortVideo;
    private readonly PostService _post;
    private readonly VideoAlbumService _videoAlbum;

    /// <summary>创建并拥有一个 API 客户端。</summary>
    /// <param name="options">
    /// 可选配置。可以设置请求超时、重试次数、代理所需的 <see cref="HttpClient"/> 注入方式，
    /// 以及是否启用网页兜底。传入 null 时使用默认配置。
    /// </param>
    /// <remarks>
    /// 此构造函数内部创建 <see cref="HttpClient"/>。如果需要复用连接、共享 Cookie 或使用代理，
    /// 应改用 <see cref="PhoenixReadApiClient(HttpClient, PhoenixReadApiOptions?)"/>。
    /// </remarks>
    public PhoenixReadApiClient(PhoenixReadApiOptions? options = null)
        : this(CreateDefaultHttpClient(), options, ownsHttpClient: true) { }

    private static HttpClient CreateDefaultHttpClient() =>
        new(
            new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(15),
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
                EnableMultipleHttp2Connections = true,
                UseCookies = false,
            }
        );

    /// <summary>使用由调用方管理的 <see cref="HttpClient"/> 创建 API 客户端。</summary>
    /// <param name="httpClient">
    /// 用于发送请求的 HTTP 客户端。可以在其处理器中配置代理、Cookie、连接池和诊断逻辑；不能为 null。
    /// </param>
    /// <param name="options">可选配置；为 null 时使用默认配置。</param>
    /// <remarks>
    /// 客户端不会销毁调用方传入的 <see cref="HttpClient"/>。调用 <see cref="Dispose"/> 后，
    /// 该 API 客户端不应继续使用，但传入的 HTTP 客户端仍由调用方负责管理。
    /// 若需使用网页扫码登录，建议在自定义处理器中关闭 <c>AllowAutoRedirect</c> 以便逐跳捕获重定向 Cookie。
    /// </remarks>
    public PhoenixReadApiClient(HttpClient httpClient, PhoenixReadApiOptions? options = null)
        : this(
            httpClient ?? throw new ArgumentNullException(nameof(httpClient)),
            options,
            ownsHttpClient: false
        ) { }

    private PhoenixReadApiClient(
        HttpClient httpClient,
        PhoenixReadApiOptions? options,
        bool ownsHttpClient
    )
    {
        Runtime = new PhoenixReadClientRuntime(httpClient, options, ownsHttpClient);
        _catalog = new CatalogService(Runtime);
        _drama = new DramaService(Runtime);
        _search = new SearchService(Runtime);
        _playback = new PlaybackService(Runtime);
        _danmaku = new DanmakuService(Runtime);
        _comment = new CommentService(Runtime);
        _circle = new CircleService(Runtime);
        _user = new UserService(Runtime, _circle);
        _history = new HistoryService(Runtime);
        _favorite = new FavoriteService(Runtime);
        _like = new LikeService(Runtime);
        _follow = new FollowService(Runtime);
        _reservation = new ReservationService(Runtime);
        _share = new ShareService(Runtime);
        _authentication = new AuthenticationService(Runtime);
        _discover = new DiscoverService(Runtime);
        _leaderboard = new LeaderboardService(Runtime);
        _shortDramaFilter = new ShortDramaFilterService(Runtime);
        _dailyRelease = new DailyReleaseService(Runtime);
        _novelCategory = new NovelCategoryService(Runtime);
        _book = new BookService(Runtime);
        _audiobook = new AudiobookService(Runtime);
        _bookChapterContent = new BookChapterContentService(Runtime);
        _notification = new NotificationService(Runtime);
        _emoticon = new EmoticonService(Runtime);
        _interaction = new InteractionService(Runtime);
        _shortVideo = new ShortVideoService(Runtime);
        _post = new PostService(Runtime);
        _videoAlbum = new VideoAlbumService(Runtime);
    }

    /// <summary>释放 API 客户端使用的资源。</summary>
    /// <remarks>
    /// 如果客户端是通过默认构造函数创建的，调用此方法会释放内部 HttpClient；如果传入了外部 HttpClient，
    /// 只释放客户端自身的运行时状态，不会释放外部 HttpClient。重复调用是安全的。
    /// </remarks>
    public void Dispose()
    {
        _bookChapterContent.Dispose();
        Runtime.Dispose();
    }
}
