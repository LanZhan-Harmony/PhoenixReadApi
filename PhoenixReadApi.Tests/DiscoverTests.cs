using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>独立 Discover 领域各发现频道协议解析、模块过滤、游标续传与参数校验单元测试。</summary>
public sealed class DiscoverTests
{
    [Test]
    public async Task ComprehensiveSubTypeSkipsInitialItemsAndContinuesWithSelectedItems()
    {
        const string tabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 8,
                    "session_id": "sess_comp",
                    "client_template": "12",
                    "cell_data": [
                      {
                        "cell_id_str": "cell_comp",
                        "show_type": 506,
                        "next_offset": 0,
                        "cell_data": [
                          {
                            "video_data": [
                              { "series_id_str": "1001", "series_title": "不应返回的默认剧" }
                            ]
                          }
                        ]
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string changeJson = """
            {
              "code": "0",
              "data": {
                "has_more": true,
                "next_offset": 20,
                "session_id": "sess_comp_2",
                "cell_view": {
                  "video_data": [
                    { "series_id_str": "2001", "series_title": "漫剧A", "ai_usage_type": 1 }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
            uri.AbsolutePath.Contains("/bookmall/cell/change/v", StringComparison.Ordinal)
                ? changeJson
                : tabJson
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        DiscoverPage<ComprehensiveDiscoverItem> page =
            await client.GetComprehensiveDiscoverPageAsync(DramaType.MotionComic);
        await Assert.That(page.Items.Count).IsEqualTo(1);
        await Assert.That(page.Items[0].Value is Drama).IsTrue();
        await Assert.That(((Drama)page.Items[0].Value!).Title).IsEqualTo("漫剧A");
        await Assert.That(((Drama)page.Items[0].Value!).IsAiGenerated).IsTrue();
        await Assert
            .That(
                handler
                    .Requests[0]
                    .Query.Contains("selected_items=motion_comic", StringComparison.Ordinal)
            )
            .IsTrue();
        await Assert
            .That(
                handler
                    .Requests[1]
                    .Query.Contains("selected_items=motion_comic", StringComparison.Ordinal)
            )
            .IsTrue();
        await Assert.That(page.HasMore).IsTrue();

        DiscoverPage<ComprehensiveDiscoverItem> page2 =
            await client.GetComprehensiveDiscoverPageAsync(DramaType.MotionComic, page.Cursor);
        await Assert.That(page2.Items.Count).IsEqualTo(1);
        await Assert
            .That(handler.Requests[2].Query.Contains("offset=20", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task CommunityReturnsOnlyPostsAndShortVideosAndPropagatesFilterIds()
    {
        const string tabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 21,
                    "session_id": "sess_comm",
                    "client_template": "12",
                    "cell_data": [
                      {
                        "cell_id_str": "7382539540172390462",
                        "show_type": 338,
                        "cell_data": [
                          {
                            "show_type": 504,
                            "cell_name": "剧单广场",
                            "post_data": [
                              { "post_id": "9001", "title": "帖子A" }
                            ]
                          },
                          {
                            "show_type": 504,
                            "cell_name": "PUGC视频",
                            "video_detail": {
                              "followed_cnt": 123,
                              "ai_usage_type": 1,
                              "ugc_user_info": {
                                "user_id": "1154959089344595",
                                "base_info": {
                                  "user_id": "1154959089344595",
                                  "user_name": "日新阅益",
                                  "user_avatar": "https://img/avatar.png"
                                }
                              },
                              "video_list": [
                                { "series_id": "9002", "series_title": "短视频A", "content_type": 1001 },
                                { "series_id": "9003", "series_title": "非短视频应过滤", "content_type": 1 }
                              ]
                            }
                          }
                        ]
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string changeJson = """
            {
              "code": "0",
              "data": {
                "has_more": false,
                "next_offset": 10,
                "cell_view": {
                  "cell_data": [
                    {
                      "post_data": [
                        { "post_id": "9004", "title": "帖子B" }
                      ]
                    }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
            uri.AbsolutePath.Contains("/bookmall/cell/change/v", StringComparison.Ordinal)
                ? changeJson
                : tabJson
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        DiscoverPage<CommunityDiscoverItem> page1 = await client.GetCommunityDiscoverPageAsync();
        await Assert.That(page1.Items.Count).IsEqualTo(2);
        await Assert.That(page1.Items[0].Value is Post).IsTrue();
        await Assert.That(page1.Items[1].Value is ShortVideo).IsTrue();
        ShortVideo sv = (ShortVideo)page1.Items[1].Value!;
        await Assert.That(sv.Author.Id).IsEqualTo("1154959089344595");
        await Assert.That(sv.Author.Name).IsEqualTo("日新阅益");
        await Assert.That(sv.Author.AvatarUrl).IsEqualTo("https://img/avatar.png");
        await Assert.That(sv.FavoriteCount).IsEqualTo(123);
        await Assert.That(sv.IsAiGenerated).IsTrue();
        await Assert.That(page1.HasMore).IsTrue();

        DiscoverPage<CommunityDiscoverItem> page2 = await client.GetCommunityDiscoverPageAsync(
            page1.Cursor
        );
        await Assert.That(page2.Items.Count).IsEqualTo(1);
        string changeQuery = handler.Requests[1].Query;
        await Assert.That(changeQuery.Contains("offset=2", StringComparison.Ordinal)).IsTrue();
        await Assert
            .That(
                changeQuery.Contains("filter_ids=9001%2C9002", StringComparison.Ordinal)
                    || changeQuery.Contains("filter_ids=9001,9002", StringComparison.Ordinal)
            )
            .IsTrue();
    }

    [Test]
    public async Task NovelClassicAndKnowledgeFilterOutRankingsAndAnchorGuessYouLike()
    {
        const string novelTabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 2,
                    "session_id": "sess_novel",
                    "client_template": "0",
                    "cell_data": [
                      {
                        "cell_id_str": "rank_cell",
                        "show_type": 355,
                        "book_data": [{ "book_id": "1", "book_name": "榜单书应过滤" }]
                      },
                      {
                        "cell_id_str": "guess_cell",
                        "show_type": 125,
                        "book_data": [
                          { "book_id": "2", "book_name": "猜你喜欢书A" },
                          { "book_id": "3", "book_name": "猜你喜欢书B" }
                        ]
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string classicTabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 11,
                    "session_id": "sess_classic",
                    "client_template": "0",
                    "cell_data": [
                      {
                        "cell_id_str": "classic_rank",
                        "show_type": 169,
                        "book_data": [{ "book_id": "10", "book_name": "推荐榜应过滤" }]
                      },
                      {
                        "cell_id_str": "classic_tags",
                        "show_type": 146,
                        "book_data": []
                      },
                      {
                        "cell_id_str": "classic_guess",
                        "show_type": 192,
                        "cell_data": [
                          {
                            "show_type": 125,
                            "book_data": [{ "book_id": "11", "book_name": "我与地坛" }]
                          }
                        ]
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string changeJson = """
            {
              "code": "0",
              "data": {
                "has_more": true,
                "next_offset": 12,
                "cell_view": {
                  "book_data": [{ "book_id": "4", "book_name": "下一页小说" }]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
        {
            if (uri.AbsolutePath.Contains("/bookmall/cell/change/v", StringComparison.Ordinal))
            {
                return changeJson;
            }
            return uri.Query.Contains("tab_type=11", StringComparison.Ordinal)
                ? classicTabJson
                : novelTabJson;
        });
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        DiscoverPage<Novel> novel1 = await client.GetNovelDiscoverPageAsync();
        await Assert.That(novel1.Items.Count).IsEqualTo(2);
        await Assert.That(novel1.Items[0].Title).IsEqualTo("猜你喜欢书A");
        await Assert
            .That(handler.Requests[0].Query.Contains("client_template=0", StringComparison.Ordinal))
            .IsTrue();

        DiscoverPage<Novel> novel2 = await client.GetNovelDiscoverPageAsync(novel1.Cursor);
        await Assert.That(novel2.Items.Count).IsEqualTo(1);
        await Assert
            .That(
                handler.Requests[1].Query.Contains("cell_id=guess_cell", StringComparison.Ordinal)
            )
            .IsTrue();
        await Assert
            .That(handler.Requests[1].Query.Contains("offset=2", StringComparison.Ordinal))
            .IsTrue();

        DiscoverPage<Novel> classic1 = await client.GetClassicDiscoverPageAsync();
        await Assert.That(classic1.Items.Count).IsEqualTo(1);
        await Assert.That(classic1.Items[0].Title).IsEqualTo("我与地坛");

        await client.GetClassicDiscoverPageAsync(classic1.Cursor);
        await Assert
            .That(
                handler
                    .Requests[3]
                    .Query.Contains("cell_id=classic_guess", StringComparison.Ordinal)
            )
            .IsTrue();
        await Assert
            .That(handler.Requests[3].Query.Contains("offset=1", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task ComicExtractsOnlyHotRecommendationsAndUsesV1ForOtherCategories()
    {
        const string tabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 9,
                    "session_id": "sess_comic",
                    "client_template": "4",
                    "cell_data": [
                      {
                        "cell_id_str": "rank_comic",
                        "show_type": 319,
                        "book_data": [{ "book_id": "100", "book_name": "排行榜漫画应过滤" }]
                      },
                      {
                        "cell_id_str": "7028545632419708936",
                        "show_type": 188,
                        "cell_name": "热门推荐",
                        "cell_url": "dragon8662://lynxview?fallbackUrl=https%3A%2F%2Freading.snssdk.com%2Fpage%3Fplan_id%253D7301139578562281523%2526tab_type%253D9",
                        "picture_data": [
                          {
                            "title": "都市",
                            "category_id": 1,
                            "book_List": [
                              { "book_id": "201", "book_name": "都市漫画A" },
                              { "book_id": "202", "book_name": "都市漫画B" }
                            ]
                          },
                          {
                            "title": "古代言情",
                            "category_id": 5,
                            "book_List": []
                          }
                        ]
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string changeV1Json = """
            {
              "code": "0",
              "data": {
                "has_more": true,
                "next_offset": 24,
                "cell_view": {
                  "picture_data": [
                    {
                      "title": "古代言情",
                      "category_id": 5,
                      "book_List": [{ "book_id": "301", "book_name": "古言漫画A" }]
                    }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
            uri.AbsolutePath.Contains("/bookmall/cell/change/v1/", StringComparison.Ordinal)
                ? changeV1Json
                : tabJson
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        IReadOnlyList<ComicHotCategory> categories = await client.GetComicDiscoverCategoriesAsync();
        await Assert.That(categories.Count).IsEqualTo(2);
        await Assert.That(categories[0].Id).IsEqualTo("1");
        await Assert.That(categories[0].Name).IsEqualTo("都市");
        await Assert.That(categories[1].Id).IsEqualTo("5");
        await Assert.That(categories[1].Name).IsEqualTo("古代言情");

        // 首次调用都市（命中缓存，不重复请求 tab/v；都市首屏无预载时走 v1）
        DiscoverPage<Comic> urban = await client.GetComicDiscoverPageAsync(categories[0].Id);
        await Assert.That(urban.Items.Count).IsEqualTo(1);
        DiscoverPage<Comic> ancient = await client.GetComicDiscoverPageAsync(categories[1].Id);
        await Assert.That(ancient.Items.Count).IsEqualTo(1);
        await Assert.That(ancient.Items[0].Title).IsEqualTo("古言漫画A");
        await Assert.That(handler.Requests.Count).IsEqualTo(3);
        string v1Query = handler.Requests[2].Query;
        await Assert.That(v1Query.Contains("category_id=5", StringComparison.Ordinal)).IsTrue();
        await Assert
            .That(v1Query.Contains("plan_id=7301139578562281523", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(v1Query.Contains("cell_id=7028545632419708936", StringComparison.Ordinal))
            .IsTrue();
        // 确认未传非法分类时直接抛 ArgumentException
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetComicDiscoverPageAsync("99999")
        );
    }

    [Test]
    public async Task MovieAndAudioVisualAnchorCorrectCellAndOffset()
    {
        const string movieTabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 14,
                    "session_id": "sess_movie",
                    "client_template": "2",
                    "cell_data": [
                      {
                        "cell_id_str": "movie_featured",
                        "show_type": 422,
                        "video_data": [{ "series_id": "1", "title": "精选电影", "content_type": 5 }]
                      },
                      {
                        "cell_id_str": "movie_rec",
                        "show_type": 400,
                        "cell_data": [
                          { "video_data": [{ "series_id": "2", "title": "电影A", "content_type": 5 }] },
                          { "video_data": [{ "series_id": "3", "title": "电影B", "content_type": 5 }] }
                        ]
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string avTabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 19,
                    "session_id": "sess_av",
                    "client_template": "2",
                    "cell_data": [
                      { "cell_id_str": "banner", "show_type": 100 },
                      {
                        "cell_id_str": "sec_1",
                        "show_type": 401,
                        "cell_data": [
                          { "show_type": 510 },
                          { "show_type": 402, "video_data": [{ "series_id": "10", "title": "剧1" }] }
                        ]
                      },
                      {
                        "cell_id_str": "sec_guoguo",
                        "show_type": 401,
                        "cell_data": [
                          { "show_type": 510 },
                          { "show_type": 402, "video_data": [{ "series_id": "11", "title": "果果1" }] },
                          { "show_type": 402, "video_data": [{ "series_id": "12", "title": "果果2" }] }
                        ]
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string changeJson = """
            { "code": "0", "data": { "has_more": false, "next_offset": 10, "cell_view": { "cell_data": [] } } }
            """;

        using RecordingHandler handler = new(uri =>
        {
            if (uri.AbsolutePath.Contains("/bookmall/cell/change/v", StringComparison.Ordinal))
            {
                return changeJson;
            }
            return uri.Query.Contains("tab_type=19", StringComparison.Ordinal)
                ? avTabJson
                : movieTabJson;
        });
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        DiscoverPage<Drama> movie = await client.GetMovieDiscoverPageAsync();
        await Assert.That(movie.Items.Count).IsEqualTo(3);
        await client.GetMovieDiscoverPageAsync(movie.Cursor);
        await Assert
            .That(handler.Requests[1].Query.Contains("cell_id=movie_rec", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(handler.Requests[1].Query.Contains("offset=2", StringComparison.Ordinal))
            .IsTrue();

        DiscoverPage<Drama> av = await client.GetAudioVisualDiscoverPageAsync();
        await Assert.That(av.Items.Count).IsEqualTo(3);
        await client.GetAudioVisualDiscoverPageAsync(av.Cursor);
        await Assert
            .That(
                handler.Requests[3].Query.Contains("cell_id=sec_guoguo", StringComparison.Ordinal)
            )
            .IsTrue();
        await Assert
            .That(handler.Requests[3].Query.Contains("offset=2", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task LiveDramaAndMotionComicFiltersParseDistinctIdsAndPropagateSelectedItems()
    {
        const string liveTabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 38,
                    "bookstore_id": 7641597620900610110,
                    "session_id": "sess_live",
                    "client_template": "12",
                    "cell_data": [
                      {
                        "cell_id_str": "7641597426175836222",
                        "show_type": 506,
                        "cell_selector": {
                          "inner_rows": [
                            {
                              "row_name": "全部主题",
                              "type": "category_dim_theme",
                              "items": [
                                { "show_name": "悬疑", "selector_item_id": "cate_165" },
                                { "show_name": "脑洞", "selector_item_id": "cate_262" }
                              ]
                            },
                            {
                              "row_name": "全部设定",
                              "type": "category_dim_role",
                              "items": [
                                { "show_name": "系统", "selector_item_id": "cate_19" }
                              ]
                            },
                            {
                              "row_name": "全部背景",
                              "type": "category_dim_epoch",
                              "items": [
                                { "show_name": "都市", "selector_item_id": "cate_1" }
                              ]
                            }
                          ]
                        }
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string motionTabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 32,
                    "bookstore_id": 7529494394383106110,
                    "session_id": "sess_mc",
                    "client_template": "12",
                    "cell_data": [
                      {
                        "cell_id_str": "7529494301202448446",
                        "show_type": 506,
                        "cell_selector": {
                          "inner_rows": [
                            {
                              "row_name": "全部主题",
                              "type": "category_dim_theme",
                              "items": [
                                { "show_name": "脑洞", "selector_item_id": "cate_755" }
                              ]
                            },
                            {
                              "row_name": "全部设定",
                              "type": "category_dim_role",
                              "items": [
                                { "show_name": "异能", "selector_item_id": "cate_598" }
                              ]
                            },
                            {
                              "row_name": "全部背景",
                              "type": "category_dim_epoch",
                              "items": [
                                { "show_name": "架空", "selector_item_id": "cate_452" }
                              ]
                            }
                          ]
                        }
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string changeJson = """
            {
              "code": "0",
              "data": {
                "has_more": true,
                "next_offset": 6,
                "session_id": "sess_filtered",
                "cell_view": {
                  "cell_data": [
                    { "video_data": [{ "series_id_str": "5001", "series_title": "筛选短剧A" }] }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
        {
            if (uri.AbsolutePath.Contains("/bookmall/cell/change/v", StringComparison.Ordinal))
            {
                return changeJson;
            }
            return uri.Query.Contains("tab_type=32", StringComparison.Ordinal)
                ? motionTabJson
                : liveTabJson;
        });
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        // 1. 同名“脑洞”在真人剧与漫剧下应保留各自不同的 ID
        IReadOnlyList<ShortDramaFilterGroup> liveFilters =
            await client.GetLiveDramaDiscoverFiltersAsync();
        IReadOnlyList<ShortDramaFilterGroup> mcFilters =
            await client.GetMotionComicDiscoverFiltersAsync();
        await Assert.That(liveFilters.Count).IsEqualTo(3);
        await Assert.That(liveFilters[0].Key).IsEqualTo("category_dim_theme");
        await Assert.That(liveFilters[0].Items[1].Value).IsEqualTo("cate_262");
        await Assert.That(mcFilters[0].Items[0].Value).IsEqualTo("cate_755");

        // 2. 真人剧组合筛选（命中缓存，不重复请求 tab/v），支持去重去空与游标续传
        DiscoverPage<Drama> livePage1 = await client.GetLiveDramaDiscoverPageAsync([
            " cate_165 ",
            "",
            "cate_19",
            "cate_165",
            "cate_1",
        ]);
        await Assert.That(livePage1.Items.Count).IsEqualTo(1);
        await Assert.That(livePage1.Items[0].Title).IsEqualTo("筛选短剧A");
        await Assert.That(handler.Requests.Count).IsEqualTo(3);
        string liveQuery1 = Uri.UnescapeDataString(handler.Requests[2].Query);
        await Assert
            .That(
                liveQuery1.Contains(
                    "selected_items=cate_165,cate_19,cate_1",
                    StringComparison.Ordinal
                )
            )
            .IsTrue();
        await Assert
            .That(liveQuery1.Contains("plan_id=7641597620900610110", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(liveQuery1.Contains("cell_id=7641597426175836222", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(liveQuery1.Contains("unlimited_selector_change_type=2", StringComparison.Ordinal))
            .IsTrue();

        DiscoverPage<Drama> livePage2 = await client.GetLiveDramaDiscoverPageAsync(
            cursor: livePage1.Cursor
        );
        await Assert.That(livePage2.Items.Count).IsEqualTo(1);
        string liveQuery2 = Uri.UnescapeDataString(handler.Requests[3].Query);
        await Assert
            .That(
                liveQuery2.Contains(
                    "selected_items=cate_165,cate_19,cate_1",
                    StringComparison.Ordinal
                )
            )
            .IsTrue();
        await Assert.That(liveQuery2.Contains("offset=6", StringComparison.Ordinal)).IsTrue();

        // 3. 漫剧组合筛选
        DiscoverPage<Drama> mcPage = await client.GetMotionComicDiscoverPageAsync([
            "cate_598",
            "cate_452",
        ]);
        await Assert.That(mcPage.Items.Count).IsEqualTo(1);
        string mcQuery = Uri.UnescapeDataString(handler.Requests[4].Query);
        await Assert
            .That(mcQuery.Contains("selected_items=cate_598,cate_452", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(mcQuery.Contains("plan_id=7529494394383106110", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task InvalidComicCategoryThrowsArgumentException()
    {
        using RecordingHandler handler = new(_ => """{"code":"0","data":{}}""");
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetComicDiscoverPageAsync("abc")
        );
    }

    private sealed class RecordingHandler(Func<Uri, string> responder) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Uri uri = request.RequestUri!;
            if (uri.AbsolutePath.StartsWith("/reading/bookapi/bookmall/", StringComparison.Ordinal))
            {
                Requests.Add(uri);
            }
            else
            {
                return Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            """{"device_id":1234567890,"install_id":9876543210}""",
                            Encoding.UTF8,
                            "application/json"
                        ),
                    }
                );
            }

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(responder(uri), Encoding.UTF8, "application/json"),
                }
            );
        }
    }
}
