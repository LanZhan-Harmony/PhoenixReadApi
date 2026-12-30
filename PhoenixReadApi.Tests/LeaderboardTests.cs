using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>小说与漫画排行榜协议映射、主/子榜切换、换一换与参数校验单元测试。</summary>
public sealed class LeaderboardTests
{
    [Test]
    public async Task NovelLeaderboardLoadsDynamicCategoriesAndMapsBoardsAudienceAndRefresh()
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
                        "show_type": 355,
                        "cell_url": "dragon8662://lynxview?url=sslocal%3A%2F%2Flynxview%3Fsurl%3Dhttps%253A%252F%252Fexample.com%252Ftemplate.js%253Fmain_algo_name%253D%2525E6%25258E%2525A8%2525E8%25258D%252590%2525E6%2525A6%25259C%25252C%2525E6%252595%252585%2525E4%2525BA%25258B%2525E6%2525A6%25259C%2526main_algo_type%253D101%25252C601%2526sub_algo_name%253D%2525E6%25258E%2525A8%2525E8%25258D%252590%2525E6%2525A6%25259C%25252C%2525E5%25258F%2525A3%2525E7%2525A2%252591%2525E6%2525A6%25259C%2526sub_algo_type%253D135%25252C104",
                        "rank_with_category_data": {
                          "category_list": [
                            { "category_id": 0, "category_name": "全部", "pic_url": "https://img/all.png" },
                            { "category_id": 19, "category_name": "系统", "pic_url": "https://img/sys.png" }
                          ]
                        }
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

        // 0. 动态获取一级分类及其二级榜单（含故事榜 601）
        IReadOnlyList<NovelLeaderboardCategory> categories =
            await client.GetNovelLeaderboardCategoriesAsync();
        await Assert.That(categories.Count).IsEqualTo(2);
        await Assert.That(categories[0].Id).IsEqualTo("0");
        await Assert.That(categories[0].Name).IsEqualTo("全部");
        await Assert.That(categories[0].IconUrl).IsEqualTo("https://img/all.png");
        await Assert.That(categories[0].Boards.Count).IsEqualTo(2);
        await Assert.That(categories[0].Boards[1].Id).IsEqualTo("601");
        await Assert.That(categories[0].Boards[1].Name).IsEqualTo("故事榜");
        await Assert.That(categories[1].Id).IsEqualTo("19");
        await Assert.That(categories[1].Boards.Count).IsEqualTo(2);
        await Assert.That(categories[1].Boards[0].Id).IsEqualTo("135");
        await Assert.That(categories[1].Boards[1].Id).IsEqualTo("104");

        // 1. 全部-推荐榜：默认 categoryId="0", boardId="101", client_req_type=1
        NovelLeaderboardPage mainRec = await client.GetNovelLeaderboardAsync(
            categories[0].Id,
            categories[0].Boards[0].Id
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
            categories[0].Id,
            categories[0].Boards[0].Id,
            sessionId: mainRec.SessionId
        );
        string q2 = handler.Requests[2].Query;
        await Assert.That(q2.Contains("client_req_type=2", StringComparison.Ordinal)).IsTrue();
        await Assert.That(q2.Contains("session_id=rank_sess_1", StringComparison.Ordinal)).IsTrue();

        // 3. 分类子榜默认推荐榜(135)；口碑榜女频(104 + gender_list_type=0)
        await client.GetNovelLeaderboardAsync(categories[1].Id);
        await Assert
            .That(handler.Requests[3].Query.Contains("algo_type=135", StringComparison.Ordinal))
            .IsTrue();
        await Assert
            .That(handler.Requests[3].Query.Contains("category_id=19", StringComparison.Ordinal))
            .IsTrue();

        await client.GetNovelLeaderboardAsync(
            categories[1].Id,
            categories[1].Boards[1].Id,
            AudienceChannel.Female
        );
        string q4 = handler.Requests[4].Query;
        await Assert.That(q4.Contains("algo_type=104", StringComparison.Ordinal)).IsTrue();
        await Assert.That(q4.Contains("gender_list_type=0", StringComparison.Ordinal)).IsTrue();

        // 仅初次请求拉取 tab/v，后续命中缓存
        int tabCalls = handler.Requests.Count(static u =>
            u.AbsolutePath.EndsWith("/bookmall/tab/v", StringComparison.Ordinal)
        );
        await Assert.That(tabCalls).IsEqualTo(1);
    }

    [Test]
    public async Task NovelLeaderboardRejectsInvalidIdsAndAllAudience()
    {
        using RecordingHandler handler = new(_ => """{"code":"0","data":{}}""");
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetNovelLeaderboardAsync(categoryId: "abc")
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetNovelLeaderboardAsync(categoryId: "0", boardId: "bad")
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetNovelLeaderboardAsync(
                categoryId: "0",
                boardId: "104",
                audience: AudienceChannel.All
            )
        );
    }

    [Test]
    public async Task ClassicLeaderboardLoadsDynamicCategoriesAndUsesClassicTabAndGenreType()
    {
        const string tabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 11,
                    "cell_data": [
                      {
                        "cell_id_str": "7224069876808155173",
                        "show_type": 169,
                        "cell_url": "dragon8662://lynxview?url=sslocal%3A%2F%2Flynxview%3Fsurl%3Dhttps%253A%252F%252Fexample.com%252Ftemplate.js%253Fmain_algo_name%253D%2525E6%25258E%2525A8%2525E8%25258D%252590%2525E6%2525A6%25259C%25252C%2525E5%252590%25258D%2525E8%252591%252597%2525E6%2525A6%25259C%2526main_algo_type%253D179%25252C181%2526sub_algo_name%253D%2525E6%25258E%2525A8%2525E8%25258D%252590%2525E6%2525A6%25259C%25252C%2525E9%2525AB%252598%2525E5%252588%252586%2525E6%2525A6%25259C%2526sub_algo_type%253D179%25252C183",
                        "rank_with_category_data": {
                          "category_list": [
                            { "category_id": 0, "category_name": "全部" },
                            { "category_id": 116, "category_name": "国学" }
                          ]
                        }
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
                "session_id": "classic_sess_1",
                "cell_view": {
                  "cell_data": [
                    { "show_type": 512, "book_data": [{ "book_id": "201", "book_name": "一读就上瘾的中国史" }] }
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

        IReadOnlyList<NovelLeaderboardCategory> categories =
            await client.GetClassicLeaderboardCategoriesAsync();
        await Assert.That(categories.Count).IsEqualTo(2);
        await Assert.That(categories[0].Boards.Count).IsEqualTo(2);
        await Assert.That(categories[0].Boards[1].Id).IsEqualTo("181");
        await Assert.That(categories[0].Boards[1].Name).IsEqualTo("名著榜");
        await Assert.That(categories[1].Id).IsEqualTo("116");
        await Assert.That(categories[1].Boards.Count).IsEqualTo(2);
        await Assert.That(categories[1].Boards[1].Id).IsEqualTo("183");

        NovelLeaderboardPage page = await client.GetClassicLeaderboardAsync("116", "183");
        await Assert.That(page.Items.Count).IsEqualTo(1);
        await Assert.That(page.Items[0].Title).IsEqualTo("一读就上瘾的中国史");
        await Assert.That(page.SupportsAudienceFilter).IsFalse();
        string query = handler.Requests[1].Query;
        await Assert.That(query.Contains("tab_type=11", StringComparison.Ordinal)).IsTrue();
        await Assert.That(query.Contains("genre_type=160", StringComparison.Ordinal)).IsTrue();
        await Assert.That(query.Contains("category_id=116", StringComparison.Ordinal)).IsTrue();
        await Assert.That(query.Contains("algo_type=183", StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    public async Task KnowledgeLeaderboardLoadsDynamicCategoriesAndUsesKnowledgeTabAndGenreType()
    {
        const string tabJson = """
            {
              "code": "0",
              "data": {
                "tab_item": [
                  {
                    "tab_type": 12,
                    "cell_data": [
                      {
                        "cell_id_str": "7202194350342668345",
                        "show_type": 169,
                        "cell_url": "dragon8662://lynxview?url=sslocal%3A%2F%2Flynxview%3Fsurl%3Dhttps%253A%252F%252Fexample.com%252Ftemplate.js%253Fmain_algo_name%253D%2525E6%25258E%2525A8%2525E8%25258D%252590%2525E6%2525A6%25259C%25252C%2525E9%252598%252585%2525E8%2525AF%2525BB%2525E6%2525A6%25259C%2526main_algo_type%253D185%25252C186%2526sub_algo_name%253D%2525E6%25258E%2525A8%2525E8%25258D%252590%2525E6%2525A6%25259C%25252C%2525E9%252598%252585%2525E8%2525AF%2525BB%2525E6%2525A6%25259C%2526sub_algo_type%253D185%25252C186",
                        "rank_with_category_data": {
                          "category_list": [
                            { "category_id": 0, "category_name": "全部" },
                            { "category_id": 2, "category_name": "文化" }
                          ]
                        }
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
                "has_more": false,
                "session_id": "knowledge_sess_1",
                "cell_view": {
                  "cell_data": [
                    { "show_type": 512, "book_data": [{ "book_id": "301", "book_name": "北齐书" }] }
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

        IReadOnlyList<NovelLeaderboardCategory> categories =
            await client.GetKnowledgeLeaderboardCategoriesAsync();
        await Assert.That(categories.Count).IsEqualTo(2);
        await Assert.That(categories[0].Boards.Count).IsEqualTo(2);
        await Assert.That(categories[0].Boards[0].Id).IsEqualTo("185");
        await Assert.That(categories[1].Id).IsEqualTo("2");
        await Assert.That(categories[1].Boards[1].Id).IsEqualTo("186");

        NovelLeaderboardPage page = await client.GetKnowledgeLeaderboardAsync("2", "186");
        await Assert.That(page.Items.Count).IsEqualTo(1);
        await Assert.That(page.Items[0].Title).IsEqualTo("北齐书");
        await Assert.That(page.SupportsAudienceFilter).IsFalse();
        string query = handler.Requests[1].Query;
        await Assert.That(query.Contains("tab_type=12", StringComparison.Ordinal)).IsTrue();
        await Assert.That(query.Contains("genre_type=160", StringComparison.Ordinal)).IsTrue();
        await Assert.That(query.Contains("category_id=2", StringComparison.Ordinal)).IsTrue();
        await Assert.That(query.Contains("algo_type=186", StringComparison.Ordinal)).IsTrue();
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
    public async Task ShortDramaLeaderboardLoadsDynamicCategoriesFiltersHistoryAndV2FieldMapping()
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
                                  "sub_title": "12月30日已更新",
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
                                  "sub_title": "根据红果已开分的所有剧集评分排序",
                                  "background_selector": {
                                    "inner_rows": [
                                      {
                                        "row_name": "综合",
                                        "items": [
                                          { "show_name": "总榜", "selector_item_id": "date_all" }
                                        ]
                                      },
                                      {
                                        "row_name": "2026年",
                                        "items": [
                                          { "show_name": "12月", "selector_item_id": "date_202612" }
                                        ]
                                      }
                                    ]
                                  },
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
                                },
                                {
                                  "show_name": "预约榜",
                                  "selector_item_id": "ranklist_subscribe"
                                }
                              ]
                            }
                          }
                        },
                        {
                          "show_name": "系列剧",
                          "selector_item_id": "series_album",
                          "sub_cell_selector": {
                            "outer_row": {
                              "items": [
                                {
                                  "show_name": "新季榜",
                                  "selector_item_id": "series_album_new_rank"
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

        // 1. 动态获取一级分类、二级榜单、筛选面板与历史期数
        IReadOnlyList<ShortDramaLeaderboardCategory> categories =
            await client.GetShortDramaLeaderboardCategoriesAsync();
        await Assert.That(categories.Count).IsEqualTo(2);
        await Assert.That(categories[0].Id).IsEqualTo("all");
        await Assert.That(categories[0].Name).IsEqualTo("全部");
        await Assert.That(categories[0].Boards.Count).IsEqualTo(3);

        ShortDramaLeaderboardBoard recBoard = categories[0].Boards[0];
        await Assert.That(recBoard.Id).IsEqualTo("ranklist_hot_sc");
        await Assert.That(recBoard.Description).IsEqualTo("12月30日已更新");
        await Assert.That(recBoard.Filters.Count).IsEqualTo(2);
        await Assert.That(recBoard.Filters[0].Name).IsEqualTo("综合");
        await Assert.That(recBoard.Filters[1].Items[0].Value).IsEqualTo("cate_11");
        await Assert.That(recBoard.HistoryFilters.Count).IsEqualTo(0);

        ShortDramaLeaderboardBoard prestigeBoard = categories[0].Boards[1];
        await Assert.That(prestigeBoard.Id).IsEqualTo("ranklist_prestige");
        await Assert.That(prestigeBoard.Filters.Count).IsEqualTo(0);
        await Assert.That(prestigeBoard.HistoryFilters.Count).IsEqualTo(2);
        await Assert
            .That(prestigeBoard.HistoryFilters[0].Key)
            .IsEqualTo("background_selected_items");
        await Assert.That(prestigeBoard.HistoryFilters[1].Items[0].Value).IsEqualTo("date_202612");

        // 2. 验证预约榜 v2 字段映射与 Upcoming 兜底 + 历史期数参数透传
        ShortDramaLeaderboardPage page = await client.GetShortDramaLeaderboardAsync(
            categoryId: "all",
            boardId: "ranklist_subscribe",
            filterItemId: "cate_11",
            historyPeriodId: "date_202612"
        );
        await Assert.That(page.BoardTitle).IsEqualTo("预约榜");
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
        await Assert
            .That(
                handler
                    .Requests[1]
                    .Query.Contains(
                        "background_selected_items=date_202612",
                        StringComparison.Ordinal
                    )
            )
            .IsTrue();

        // 3. 验证非 all 分类标题拼接与非法组合校验
        ShortDramaLeaderboardPage seriesPage = await client.GetShortDramaLeaderboardAsync(
            categoryId: "series_album"
        );
        await Assert.That(seriesPage.BoardTitle).IsEqualTo("系列剧新季榜");

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetShortDramaLeaderboardAsync(
                categoryId: "series_album",
                boardId: "ranklist_hot_sc"
            )
        );
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetShortDramaLeaderboardAsync(categoryId: "unknown_category")
        );

        // 仅初次请求拉取 plan，后续命中缓存
        int planCalls = handler.Requests.Count(static u =>
            u.AbsolutePath.Contains("/reading/bookapi/plan/", StringComparison.Ordinal)
        );
        await Assert.That(planCalls).IsEqualTo(1);
    }

    [Test]
    public async Task ShortDramaLeaderboardDetectsAiGeneratedFromVideoCategoryTypeAndAiBoard()
    {
        const string planJson = """
            {
              "code": "0",
              "data": [
                {
                  "cell_id_str": "rank_cell",
                  "cell_selector": {
                    "outer_row": {
                      "items": [
                        {
                          "show_name": "全部",
                          "selector_item_id": "all",
                          "sub_cell_selector": {
                            "outer_row": {
                              "items": [
                                { "show_name": "推荐榜", "selector_item_id": "ranklist_hot_sc" }
                              ]
                            }
                          }
                        },
                        {
                          "show_name": "AI剧",
                          "selector_item_id": "ai_playlet",
                          "sub_cell_selector": {
                            "outer_row": {
                              "items": [
                                { "show_name": "预约榜", "selector_item_id": "ai_playlet_subscribe" }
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
                        },
                        {
                          "series_id": "9003",
                          "title": "仅带漫剧角标的剧集",
                          "content_type": 1004,
                          "sub_title_list": [{ "content": "漫剧", "data_type": 32 }]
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

        // 非 ai_playlet 分类下：9001 通过 video_category_type、9003 通过“漫剧”角标识别为 true，9002 为 false
        ShortDramaLeaderboardPage allPage = await client.GetShortDramaLeaderboardAsync(
            categoryId: "all",
            boardId: "ranklist_hot_sc"
        );
        await Assert.That(allPage.Items[0].IsAiGenerated).IsTrue();
        await Assert.That(allPage.Items[1].IsAiGenerated).IsFalse();
        await Assert.That(allPage.Items[2].IsAiGenerated).IsTrue();

        // ai_playlet 分类下（如预约榜）：即使服务端缺省全部字段也应兜底为 true
        ShortDramaLeaderboardPage aiReservation = await client.GetShortDramaLeaderboardAsync(
            categoryId: "ai_playlet",
            boardId: "ai_playlet_subscribe"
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
