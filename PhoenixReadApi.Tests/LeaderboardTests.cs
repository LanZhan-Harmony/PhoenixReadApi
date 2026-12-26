using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>小说与漫画排行榜协议映射、主/子榜切换、换一换与参数校验单元测试。</summary>
public sealed class LeaderboardTests
{
    [Test]
    public async Task NovelLeaderboardMapsMainAndSubAlgoTypesAudienceAndRefresh()
    {
        const string tabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 2,
                    "cell_data": [
                      {
                        "cell_id_str": "7098235271900037133",
                        "show_type": 355
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string rankJson = """
            {
              "code": "0",
              "data": {
                "has_more": true,
                "session_id": "rank_sess_1",
                "cell_view": {
                  "show_gender_type": true,
                  "cell_data": [
                    { "show_type": 512, "book_data": [{ "book_id": "101", "book_name": "榜首小说" }] },
                    { "show_type": 512, "book_data": [{ "book_id": "102", "book_name": "第二小说" }] }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
            uri.AbsolutePath.Contains("/bookmall/cell/change/v1/", StringComparison.Ordinal)
                ? rankJson
                : tabJson
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        // 1. 全部-推荐榜：algo_type=101, client_req_type=1
        NovelLeaderboardPage mainRec = await client.GetNovelLeaderboardAsync(
            NovelLeaderboardType.Recommend,
            NovelLeaderboardCategory.All
        );
        await Assert.That(mainRec.Items.Count).IsEqualTo(2);
        await Assert.That(mainRec.CanRefresh).IsTrue();
        await Assert.That(mainRec.SupportsAudienceFilter).IsTrue();
        await Assert.That(mainRec.SessionId).IsEqualTo("rank_sess_1");
        string q1 = handler.Requests[1].Query;
        await Assert.That(q1.Contains("algo_type=101", StringComparison.Ordinal)).IsTrue();
        await Assert.That(q1.Contains("category_id=0", StringComparison.Ordinal)).IsTrue();
        await Assert.That(q1.Contains("client_req_type=1", StringComparison.Ordinal)).IsTrue();
        await Assert.That(q1.Contains("gender_list_type=1", StringComparison.Ordinal)).IsTrue();

        // 2. 换一换：client_req_type=2 + session_id
        await client.GetNovelLeaderboardAsync(
            NovelLeaderboardType.Recommend,
            NovelLeaderboardCategory.All,
            sessionId: mainRec.SessionId
        );
        string q2 = handler.Requests[2].Query;
        await Assert.That(q2.Contains("client_req_type=2", StringComparison.Ordinal)).IsTrue();
        await Assert.That(q2.Contains("session_id=rank_sess_1", StringComparison.Ordinal)).IsTrue();

        // 3. 分类子榜-推荐榜：自动映射 algo_type=135；口碑榜女频：algo_type=104 + gender_list_type=0
        await client.GetNovelLeaderboardAsync(
            NovelLeaderboardType.Recommend,
            NovelLeaderboardCategory.System
        );
        await Assert
            .That(handler.Requests[3].Query.Contains("algo_type=135", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(handler.Requests[3].Query.Contains("category_id=19", StringComparison.Ordinal))
            .IsTrue();

        await client.GetNovelLeaderboardAsync(
            NovelLeaderboardType.Reputation,
            NovelLeaderboardCategory.System,
            AudienceChannel.Female
        );
        string q4 = handler.Requests[4].Query;
        await Assert.That(q4.Contains("algo_type=104", StringComparison.Ordinal)).IsTrue();
        await Assert.That(q4.Contains("gender_list_type=0", StringComparison.Ordinal)).IsTrue();

        // 仅初次请求拉取 tab/v，后续命中 cell_id 缓存
        int tabCalls = handler.Requests.Count(static u =>
            u.AbsolutePath.EndsWith("/bookmall/tab/v", StringComparison.Ordinal)
        );
        await Assert.That(tabCalls).IsEqualTo(1);
    }

    [Test]
    public async Task NovelLeaderboardRejectsInvalidSubBoardAndAllAudience()
    {
        using RecordingHandler handler = new(_ => """{"code":"0","data":{}}""");
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetNovelLeaderboardAsync(
                NovelLeaderboardType.HotSearch,
                NovelLeaderboardCategory.Urban
            )
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetNovelLeaderboardAsync(
                NovelLeaderboardType.DarkHorse,
                NovelLeaderboardCategory.System
            )
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetNovelLeaderboardAsync(
                NovelLeaderboardType.Following,
                NovelLeaderboardCategory.Fantasy
            )
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetNovelLeaderboardAsync(
                NovelLeaderboardType.Reputation,
                NovelLeaderboardCategory.All,
                AudienceChannel.All
            )
        );
    }

    [Test]
    public async Task ComicLeaderboardCachesMetaAndMapsAlgoTypes()
    {
        const string tabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 9,
                    "cell_data": [
                      {
                        "cell_id_str": "7109734965792735240",
                        "show_type": 319,
                        "cell_url": "dragon8662://lynxview?fallbackUrl=https%3A%2F%2Freading.snssdk.com%2Ftoday%3Fplan_id%253D7301139578562281523"
                      }
                    ]
                  }
                ]
              }
            }
            """;

        const string comicRankJson = """
            {
              "code": "0",
              "data": {
                "has_more": false,
                "next_offset": 30,
                "cell_view": {
                  "book_data": [
                    { "book_id": "501", "book_name": "乒乓双子" },
                    { "book_id": "502", "book_name": "危险之恋" }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
            uri.AbsolutePath.Contains("/bookmall/cell/change/v1/", StringComparison.Ordinal)
                ? comicRankJson
                : tabJson
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        IReadOnlyList<Comic> rec = await client.GetComicLeaderboardAsync(
            ComicLeaderboardType.Recommend
        );
        IReadOnlyList<Comic> female = await client.GetComicLeaderboardAsync(
            ComicLeaderboardType.Female
        );

        await Assert.That(rec.Count).IsEqualTo(2);
        await Assert.That(rec[0].Title).IsEqualTo("乒乓双子");
        await Assert.That(female.Count).IsEqualTo(2);
        await Assert.That(handler.Requests.Count).IsEqualTo(3);

        string q1 = handler.Requests[1].Query;
        await Assert.That(q1.Contains("algo_type=159", StringComparison.Ordinal)).IsTrue();
        await Assert
            .That(q1.Contains("plan_id=7301139578562281523", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(q1.Contains("cell_id=7109734965792735240", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(handler.Requests[2].Query.Contains("algo_type=161", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task ShortDramaLeaderboardFiltersAndV2FieldMappingWork()
    {
        const string planJson = """
            {
              "code": "0",
              "data": [
                {
                  "cell_id_str": "7470092475068071998",
                  "cell_selector": {
                    "outer_row": {
                      "items": [
                        {
                          "show_name": "全部",
                          "selector_item_id": "all",
                          "sub_cell_selector": {
                            "outer_row": {
                              "items": [
                                {
                                  "show_name": "推荐榜",
                                  "selector_item_id": "ranklist_hot_sc",
                                  "panel_selector": {
                                    "inner_rows": [
                                      {
                                        "row_name": "综合",
                                        "items": [
                                          { "show_name": "总榜", "selector_item_id": "" },
                                          { "show_name": "女频", "selector_item_id": "gender_female" }
                                        ]
                                      },
                                      {
                                        "row_name": "时代背景",
                                        "items": [
                                          { "show_name": "乡村", "selector_item_id": "cate_11" }
                                        ]
                                      }
                                    ]
                                  }
                                },
                                {
                                  "show_name": "臻果榜",
                                  "selector_item_id": "ranklist_prestige",
                                  "panel_selector": {
                                    "inner_rows": [
                                      {
                                        "row_name": "综合",
                                        "items": [
                                          { "show_name": "女频", "selector_item_id": "gender_female" }
                                        ]
                                      }
                                    ]
                                  }
                                }
                              ]
                            }
                          }
                        }
                      ]
                    }
                  }
                }
              ]
            }
            """;

        const string rankJson = """
            {
              "code": "0",
              "data": {
                "has_more": true,
                "next_offset": 10,
                "session_id": "v2_sess",
                "cell_view": {
                  "cell_data": [
                    {
                      "video_data": [
                        {
                          "series_id": "8001",
                          "title": "测试AI预约剧",
                          "score": "8.2",
                          "content_type": 1007,
                          "rec_text_item": { "RecommendText": "3965万期待" },
                          "sub_title_list": [
                            { "content": "AI剧", "data_type": 32 },
                            { "content": "古装", "data_type": 3 }
                          ],
                          "secondary_info_list": [
                            { "content": "评分9.4", "rec_type": 21 },
                            { "content": "4866万热度", "rec_type": 50 },
                            { "content": "494.9万人预约", "rec_type": 5 },
                            { "content": "456.3万次点赞", "rec_type": 0 },
                            { "content": "预计1月15日上线", "rec_type": 0 }
                          ],
                          "subscribe_item": {
                            "schema": "dragon8662://videoDetail?book_id=9001,9002&player_container_type=pugc_trailer_video"
                          }
                        }
                      ]
                    }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
            uri.AbsolutePath.Contains("/reading/bookapi/plan/", StringComparison.Ordinal)
                ? planJson
                : rankJson
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        // 1. 获取动态筛选面板（推荐榜有 2 组；臻果榜因服务端忽略返回空列表）
        IReadOnlyList<ShortDramaFilterGroup> recFilters =
            await client.GetShortDramaLeaderboardFiltersAsync(
                ShortDramaLeaderboardCategory.All,
                ShortDramaLeaderboardType.Recommend
            );
        await Assert.That(recFilters.Count).IsEqualTo(2);
        await Assert.That(recFilters[0].Name).IsEqualTo("综合");
        await Assert.That(recFilters[1].Items[0].Value).IsEqualTo("cate_11");

        IReadOnlyList<ShortDramaFilterGroup> prestigeFilters =
            await client.GetShortDramaLeaderboardFiltersAsync(
                ShortDramaLeaderboardCategory.All,
                ShortDramaLeaderboardType.Prestige
            );
        await Assert.That(prestigeFilters.Count).IsEqualTo(0);

        // 2. 验证预约榜 v2 字段映射与 Upcoming 兜底
        ShortDramaLeaderboardPage page = await client.GetShortDramaLeaderboardAsync(
            ShortDramaLeaderboardCategory.All,
            ShortDramaLeaderboardType.Reservation,
            filterItemId: "cate_11"
        );
        await Assert.That(page.Items.Count).IsEqualTo(1);
        Drama d = page.Items[0];
        await Assert.That(d.Status).IsEqualTo(ReleaseStatus.Upcoming);
        await Assert.That(d.IsAiGenerated).IsTrue();
        await Assert.That(d.Score).IsEqualTo(9.4);
        await Assert.That(d.Heat).IsEqualTo(48660000);
        await Assert.That(d.FavoriteCount).IsEqualTo(4949000);
        await Assert.That(d.LikeCount).IsEqualTo(4563000);
        await Assert.That(d.OnlineDate).IsEqualTo("预计1月15日上线");
        await Assert.That(d.TrailerVideoIds.Count).IsEqualTo(2);
        await Assert
            .That(
                handler
                    .Requests[1]
                    .Query.Contains(
                        "sub_selected_items=ranklist_subscribe",
                        StringComparison.Ordinal
                    )
            )
            .IsTrue();
        await Assert
            .That(
                handler
                    .Requests[1]
                    .Query.Contains("panel_selected_items=cate_11", StringComparison.Ordinal)
            )
            .IsTrue();

        // 3. 验证非法组合校验
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetShortDramaLeaderboardAsync(
                ShortDramaLeaderboardCategory.SeriesAlbum,
                ShortDramaLeaderboardType.HotPlay
            )
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetShortDramaLeaderboardAsync(
                ShortDramaLeaderboardCategory.MotionComic,
                ShortDramaLeaderboardType.MustWatch
            )
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetShortDramaLeaderboardAsync(
                ShortDramaLeaderboardCategory.LiveDrama,
                ShortDramaLeaderboardType.NewSeason
            )
        );
    }

    [Test]
    public async Task ShortDramaLeaderboardDetectsAiGeneratedFromVideoCategoryTypeAndAiBoard()
    {
        const string planJson =
            """{"code":"0","data":[{"cell_id_str":"rank_cell","cell_selector":{"outer_row":{"items":[]}}}]}""";
        const string rankJson = """
            {
              "code": "0",
              "data": {
                "has_more": false,
                "next_offset": 2,
                "cell_view": {
                  "cell_data": [
                    {
                      "video_data": [
                        {
                          "series_id": "9001",
                          "title": "仅带video_category_type的AI剧",
                          "content_type": 1004,
                          "video_category_type": "ai_video",
                          "sub_title_list": [{ "content": "古装", "data_type": 3 }]
                        },
                        {
                          "series_id": "9002",
                          "title": "缺省全部AI标记的预约AI剧",
                          "content_type": 1007,
                          "sub_title_list": [{ "content": "古代", "data_type": 3 }]
                        }
                      ]
                    }
                  ]
                }
              }
            }
            """;

        using RecordingHandler handler = new(uri =>
            uri.AbsolutePath.Contains("/reading/bookapi/plan/", StringComparison.Ordinal)
                ? planJson
                : rankJson
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        // 非 AiDrama 分类下：9001 应通过 video_category_type="ai_video" 识别为 true，9002 为 false
        ShortDramaLeaderboardPage allPage = await client.GetShortDramaLeaderboardAsync(
            ShortDramaLeaderboardCategory.All,
            ShortDramaLeaderboardType.Recommend
        );
        await Assert.That(allPage.Items[0].IsAiGenerated).IsTrue();
        await Assert.That(allPage.Items[1].IsAiGenerated).IsFalse();

        // AiDrama 分类下（如预约榜）：即使服务端缺省全部字段也应兜底为 true
        ShortDramaLeaderboardPage aiReservation = await client.GetShortDramaLeaderboardAsync(
            ShortDramaLeaderboardCategory.AiDrama,
            ShortDramaLeaderboardType.Reservation
        );
        await Assert.That(aiReservation.Items[0].IsAiGenerated).IsTrue();
        await Assert.That(aiReservation.Items[1].IsAiGenerated).IsTrue();
        await Assert.That(aiReservation.Items[1].Status).IsEqualTo(ReleaseStatus.Upcoming);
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
            if (uri.AbsolutePath.StartsWith("/reading/bookapi/", StringComparison.Ordinal))
            {
                Requests.Add(uri);
                return Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            responder(uri),
                            Encoding.UTF8,
                            "application/json"
                        ),
                    }
                );
            }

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
    }
}
