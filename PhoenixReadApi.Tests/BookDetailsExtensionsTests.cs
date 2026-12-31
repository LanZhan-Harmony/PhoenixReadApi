using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>小说、漫画与有声听书详情与独立关联/推荐接口单元测试。</summary>
public sealed class BookDetailsExtensionsTests
{
    [Test]
    public async Task NovelDetailsAndStandaloneExtensionApisWork()
    {
        List<string> paths = [];
        string? planQuery = null;

        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            paths.Add(path);

            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/directory/all_items/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "book_info": {"book_id": "100", "book_name": "测试小说", "source": "名田文化", "publishing_house": "湖南文艺出版社", "isbn": "9787540496715", "publish_time": "1593532800", "create_time": "2022-10-31T17:00:40+08:00", "last_chapter_update_time": "1669365654", "last_chapter_title": "写在故事旁边", "read_count": 29773, "read_count_all": 6319724, "shelf_cnt_history": 1343513},
                        "item_data_list": [{"item_id": "101", "title": "第1章"}]
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/plan/v:version/")
            {
                planQuery = request.RequestUri?.Query;
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [
                        {
                          "cell_name": "“木小玥”其他作品",
                          "show_type": 362,
                          "book_data": [
                            {"book_id": "111", "book_name": "替身沦陷"},
                            {"book_id": "112", "book_name": "重生在折辱失忆太子前"}
                          ]
                        },
                        {
                          "cell_name": "名田文化",
                          "cell_id_str": "7210687403504173111",
                          "show_type": 365,
                          "cell_url": "dragon8662://lynxview?url=sslocal%3A%2F%2Flynxview%3Fsurl%3Dhttps%253A%252F%252Freading.snssdk.com%252Ftemplate.js%253Fcell_gender%253D0%2526cell_id%253D7210687403504173111%2526cell_name%253D%2525E5%252590%25258D%2525E7%252594%2525B0%2525E6%252596%252587%2525E5%25258C%252596%2526plan_id%253D7211037683651444795%2526tab_type%253D0",
                          "book_data": [
                            {"book_id": "501", "book_name": "长安的荔枝", "source": "名田文化"}
                          ]
                        },
                        {
                          "cell_name": "相似书单",
                          "show_type": 363,
                          "book_data": [
                            {"book_id": "999", "book_name": "应被过滤掉的书"}
                          ]
                        }
                      ]
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/bookmall/cell/change/v1/")
            {
                string query = request.RequestUri?.Query ?? string.Empty;
                if (query.Contains("offset=31", StringComparison.Ordinal))
                {
                    return JsonResponse(
                        """
                        {
                          "code": 0,
                          "message": "ok",
                          "data": {
                            "has_more": false,
                            "next_offset": 32,
                            "cell_view": {
                              "cell_name": "名田文化",
                              "book_data": [
                                {"book_id": "502", "book_name": "太白金星有点烦", "source": "名田文化"}
                              ]
                            }
                          }
                        }
                        """
                    );
                }

                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "has_more": true,
                        "next_offset": 31,
                        "cell_view": {
                          "cell_name": "名田文化",
                          "book_data": [
                            {"book_id": "501", "book_name": "长安的荔枝", "source": "名田文化", "word_number": 90729, "read_count_all": 4919988, "shelf_cnt_history": 1642637}
                          ]
                        }
                      }
                    }
                    """
                );
            }

            if (path == "/reading/reader/book/lastpage/recommend/v:version/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [{"book_id": "201", "book_name": "还在读小说A"}]
                    }
                    """
                );
            }

            if (path == "/reading/reader/book/recommend_data_plan/v:version/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "cell_data": [
                          {
                            "cell_name": "关联作品",
                            "show_type": 376,
                            "video_data": [
                              {
                                "series_id": "301",
                                "title": "改编短剧A",
                                "video_desc": "改编简介A",
                                "cover": "https://img.example/cover.jpg",
                                "episode_cnt": 80,
                                "play_cnt": 12345,
                                "score": "8.2",
                                "create_time": "1742636551",
                                "category_schema": "[{\"category_id\":474,\"name\":\"日久生情\"},{\"category_id\":84,\"name\":\"皇后\"},{\"category_id\":758,\"name\":\"古代\"}]",
                                "video_detail": {
                                  "series_id_str": "301",
                                  "series_status": 1,
                                  "episode_right_text": "共80集",
                                  "followed_cnt": 998877,
                                  "ai_usage_type": 0,
                                  "celebrities": [
                                    {
                                      "celebrity_id": "501",
                                      "nickname": "演员甲",
                                      "role_name": "主角甲",
                                      "sub_title": "饰 主角甲"
                                    }
                                  ]
                                }
                              }
                            ],
                            "book_data": [{"book_id": "401", "book_name": "改编有声书A"}]
                          }
                        ]
                      }
                    }
                    """
                );
            }

            return JsonResponse("""{"code":0,"message":"ok"}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions
            {
                DeviceId = "1234567890",
                InstallId = "9876543210",
                RetryCount = 1,
            }
        );

        NovelDetails details = await client.GetNovelDetailsAsync("100");
        await Assert.That(details.Novel.Title).IsEqualTo("测试小说");
        await Assert.That(details.Novel.ActiveReaderCount).IsEqualTo(29773);
        await Assert.That(details.Novel.CopyrightOwner).IsEqualTo("名田文化");
        await Assert.That(details.Novel.Publisher).IsEqualTo("湖南文艺出版社");
        await Assert.That(details.Novel.Isbn).IsEqualTo("9787540496715");
        await Assert.That(details.Novel.PublishedAtUnixSeconds).IsEqualTo(1593532800);
        await Assert.That(details.Novel.CreatedAtUnixSeconds).IsEqualTo(1667206840);
        await Assert.That(details.Novel.UpdatedAtUnixSeconds).IsEqualTo(1669365654);
        await Assert.That(details.Novel.LatestChapterTitle).IsEqualTo("写在故事旁边");
        await Assert.That(details.Novel.TotalReadCount).IsEqualTo(6319724);
        await Assert.That(details.Novel.FavoriteCount).IsEqualTo(1343513);
        // 主详情不应额外请求推荐或同作者接口
        await Assert.That(paths.Contains("/reading/bookapi/plan/v:version/")).IsFalse();
        await Assert
            .That(paths.Contains("/reading/reader/book/lastpage/recommend/v:version/"))
            .IsFalse();
        await Assert
            .That(paths.Contains("/reading/reader/book/recommend_data_plan/v:version/"))
            .IsFalse();

        // 无 cell_url 时回退到 plan/v 自带条目
        NovelPage sameAuthor = await client.GetNovelSameAuthorNovelsAsync("100");
        await Assert.That(planQuery).IsNotNull();
        await Assert.That(planQuery!.Contains("scene=10", StringComparison.Ordinal)).IsTrue();
        await Assert
            .That(planQuery.Contains("from=detailpage_booklist", StringComparison.Ordinal))
            .IsTrue();
        await Assert.That(planQuery.Contains("limit=0", StringComparison.Ordinal)).IsTrue();
        await Assert.That(sameAuthor.Items.Count).IsEqualTo(2);
        await Assert.That(sameAuthor.Items[0].Title).IsEqualTo("替身沦陷");
        await Assert.That(sameAuthor.Items[1].Title).IsEqualTo("重生在折辱失忆太子前");
        await Assert.That(sameAuthor.HasMore).IsFalse();

        // 有 cell_url 时走 bookmall/cell/change/v1/ 分页
        NovelPage copyrightPage1 = await client.GetNovelSameCopyrightOwnerNovelsAsync("100");
        await Assert.That(copyrightPage1.Name).IsEqualTo("名田文化");
        await Assert.That(copyrightPage1.HasMore).IsTrue();
        await Assert.That(copyrightPage1.NextOffset).IsEqualTo(31);
        await Assert.That(copyrightPage1.Items.Count).IsEqualTo(1);
        await Assert.That(copyrightPage1.Items[0].Title).IsEqualTo("长安的荔枝");
        await Assert.That(copyrightPage1.Items[0].CopyrightOwner).IsEqualTo("名田文化");
        await Assert.That(copyrightPage1.Items[0].Publisher).IsEqualTo(string.Empty);
        await Assert.That(copyrightPage1.Items[0].WordCount).IsEqualTo(90729);
        await Assert.That(copyrightPage1.Items[0].TotalReadCount).IsEqualTo(4919988);
        await Assert.That(copyrightPage1.Items[0].FavoriteCount).IsEqualTo(1642637);

        NovelPage copyrightPage2 = await client.GetNovelSameCopyrightOwnerNovelsAsync(
            "100",
            offset: copyrightPage1.NextOffset
        );
        await Assert.That(copyrightPage2.HasMore).IsFalse();
        await Assert.That(copyrightPage2.Items.Count).IsEqualTo(1);
        await Assert.That(copyrightPage2.Items[0].Title).IsEqualTo("太白金星有点烦");

        IReadOnlyList<Novel> related = await client.GetNovelRelatedNovelsAsync("100");
        await Assert.That(related.Count).IsEqualTo(1);
        await Assert.That(related[0].Title).IsEqualTo("还在读小说A");

        IReadOnlyList<NovelAdaptationItem> adaptations = await client.GetNovelAdaptationsAsync(
            "100"
        );
        await Assert.That(adaptations.Count).IsEqualTo(2);
        Drama adaptedDrama = (Drama)adaptations[0].Value!;
        await Assert.That(adaptedDrama.Id).IsEqualTo("301");
        await Assert.That(adaptedDrama.Title).IsEqualTo("改编短剧A");
        await Assert.That(adaptedDrama.Description).IsEqualTo("改编简介A");
        await Assert.That(adaptedDrama.CoverUrl).IsEqualTo("https://img.example/cover.jpg");
        await Assert.That(adaptedDrama.Score).IsEqualTo(8.2);
        await Assert.That(adaptedDrama.EpisodeCount).IsEqualTo(80);
        await Assert.That(adaptedDrama.PlayCount).IsEqualTo(12345);
        await Assert.That(adaptedDrama.Category).IsEqualTo("日久生情");
        await Assert.That(string.Join(',', adaptedDrama.Tags)).IsEqualTo("日久生情,皇后,古代");
        await Assert.That(adaptedDrama.Remark).IsEqualTo("共80集");
        await Assert.That(adaptedDrama.FavoriteCount).IsEqualTo(998877);
        await Assert.That(adaptedDrama.CreatedAtUnixSeconds).IsEqualTo(1742636551);
        await Assert.That(adaptedDrama.Status).IsEqualTo(ReleaseStatus.Completed);
        await Assert.That(adaptedDrama.Credits.Count).IsEqualTo(1);
        await Assert.That(adaptedDrama.Credits[0].User.Name).IsEqualTo("演员甲");
        await Assert.That(adaptedDrama.IsAiGenerated).IsFalse();
        await Assert.That(adaptations[1].Value is Audiobook).IsTrue();
    }

    [Test]
    public async Task NovelSameAuthorPropagatesServerError()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/plan/v:version/")
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            }

            return JsonResponse("""{"code":0,"message":"ok"}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions
            {
                DeviceId = "1234567890",
                InstallId = "9876543210",
                RetryCount = 1,
            }
        );

        await Assert.ThrowsAsync<PhoenixReadApiHttpException>(async () =>
            await client.GetNovelSameAuthorNovelsAsync("100")
        );
    }

    [Test]
    public async Task ComicDetailsMapsRecommendationsAndFetchesThumbnails()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/comic_tab/comic_detail/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "comic_data": {"book_id": "500", "book_name": "测试漫画", "related_novel_bookid": "599", "source": "YZK", "create_time": "2022-07-29T11:37:30+08:00", "last_publish_time": "1665676837", "last_chapter_title": "第98话", "read_count": 2800, "read_count_all": 2475785, "shelf_cnt_history": 276776},
                        "rec_data": {
                          "rec_comic_data": [{"book_id": "501", "book_name": "推荐漫画A"}],
                          "rec_book_data": [{"book_id": "502", "book_name": "同类小说A"}]
                        }
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/directory/all_items/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "item_data_list": [{"item_id": "601", "title": "第1话"}]
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/directory/all_infos/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [
                        {"item_id": "601", "chapter_thumb_url": "https://img.example.com/601.heic"}
                      ]
                    }
                    """
                );
            }

            return JsonResponse("""{"code":0,"message":"ok"}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions
            {
                DeviceId = "1234567890",
                InstallId = "9876543210",
                RetryCount = 1,
            }
        );

        ComicDetails details = await client.GetComicDetailsAsync("500");
        await Assert.That(details.Comic.SourceNovelId).IsEqualTo("599");
        await Assert.That(details.Comic.CopyrightOwner).IsEqualTo("YZK");
        await Assert.That(details.Comic.CreatedAtUnixSeconds).IsEqualTo(1659065850);
        await Assert.That(details.Comic.UpdatedAtUnixSeconds).IsEqualTo(1665676837);
        await Assert.That(details.Comic.LatestChapterTitle).IsEqualTo("第98话");
        await Assert.That(details.Comic.ActiveReaderCount).IsEqualTo(2800);
        await Assert.That(details.Comic.TotalReadCount).IsEqualTo(2475785);
        await Assert.That(details.Comic.FavoriteCount).IsEqualTo(276776);
        await Assert.That(details.RecommendedComics.Count).IsEqualTo(1);
        await Assert.That(details.RecommendedComics[0].Title).IsEqualTo("推荐漫画A");
        await Assert.That(details.RelatedNovels.Count).IsEqualTo(1);
        await Assert.That(details.RelatedNovels[0].Title).IsEqualTo("同类小说A");

        IReadOnlyDictionary<string, string> thumbs = await client.GetComicChapterThumbnailsAsync(
            details.Chapters
        );
        await Assert.That(thumbs.Count).IsEqualTo(1);
        await Assert.That(thumbs["601"]).IsEqualTo("https://img.example.com/601.heic");
    }

    [Test]
    public async Task AudiobookDetailsStaysLightAndRecommendationsApiWorks()
    {
        List<string> paths = [];

        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            paths.Add(path);

            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/audio/detail/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "book_id": "700",
                        "book_name": "真人有声书",
                        "author": "东周公子南（主播：汉大）",
                        "original_author": "东周公子南",
                        "source": "汉大",
                        "create_time": "2025-03-03T22:41:09+08:00",
                        "last_chapter_update_time": "1798459650",
                        "last_chapter_title": "823兰陵萧02",
                        "related_novel_bookid": "800"
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/directory/all_items/v")
            {
                return JsonResponse("""{"code":0,"message":"ok","data":{"item_data_list":[]}}""");
            }

            if (path == "/reading/reader/recommend/book/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "plan_data": {
                        "cell_data": [
                          {
                            "cell_name": "主播其他书籍",
                            "show_type": 326,
                            "book_data": [{"book_id": "701", "book_name": "主播另一本书"}]
                          }
                        ]
                      },
                      "data": [{"book_id": "702", "book_name": "大家在听A"}]
                    }
                    """
                );
            }

            return JsonResponse("""{"code":0,"message":"ok"}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions
            {
                DeviceId = "1234567890",
                InstallId = "9876543210",
                RetryCount = 1,
            }
        );

        AudiobookDetails details = await client.GetAudiobookDetailsAsync("700");
        await Assert.That(details.Audiobook.SourceNovelId).IsEqualTo("800");
        await Assert.That(details.Audiobook.OriginalAuthorName).IsEqualTo("东周公子南");
        await Assert.That(details.Audiobook.CopyrightOwner).IsEqualTo("汉大");
        await Assert.That(details.Audiobook.CreatedAtUnixSeconds).IsEqualTo(1741012869);
        await Assert.That(details.Audiobook.UpdatedAtUnixSeconds).IsEqualTo(1798459650);
        await Assert.That(details.Audiobook.LatestChapterTitle).IsEqualTo("823兰陵萧02");
        // 主详情不应额外请求原著详情或推荐接口
        await Assert.That(paths.Contains("/reading/bookapi/multi-detail/v")).IsFalse();
        await Assert.That(paths.Contains("/reading/reader/recommend/book/")).IsFalse();

        AudiobookRecommendations recommendations = await client.GetAudiobookRecommendationsAsync(
            "700"
        );
        await Assert.That(recommendations.NarratorOtherAudiobooks.Count).IsEqualTo(1);
        await Assert
            .That(recommendations.NarratorOtherAudiobooks[0].Title)
            .IsEqualTo("主播另一本书");
        await Assert.That(recommendations.RecommendedAudiobooks.Count).IsEqualTo(1);
        await Assert.That(recommendations.RecommendedAudiobooks[0].Title).IsEqualTo("大家在听A");
    }

    [Test]
    public async Task AudiobookRecommendationsPropagatesProviderError()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/reader/recommend/book/")
            {
                return JsonResponse("""{"code":"10001","message":"BAD_PARAM"}""");
            }

            return JsonResponse("""{"code":0,"message":"ok"}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions
            {
                DeviceId = "1234567890",
                InstallId = "9876543210",
                RetryCount = 1,
            }
        );

        await Assert.ThrowsAsync<PhoenixReadApiProviderException>(async () =>
            await client.GetAudiobookRecommendationsAsync("700")
        );
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}
