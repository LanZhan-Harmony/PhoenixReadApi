using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>
/// 7 路强类型搜索、C# 15 原生 Union、红果圈模型复用与短视频直接解析的确定性测试。
/// </summary>
public sealed class AlbumAndShortVideoTests
{
    [Test]
    public async Task TestSearchUsersAsync_MapsUserAvatarField()
    {
        const string searchJson = """
            {
              "code": 0,
              "message": "success",
              "search_tabs": [
                {
                  "tab_type": 27,
                  "data": [
                    {
                      "celebrity_user_list": [
                        {
                          "user_id": "3112051666323866",
                          "base_info": {
                            "user_id": "3112051666323866",
                            "user_name": "刘念",
                            "user_avatar": "https://example.com/avatar-liunian.jpg",
                            "desc": "短剧演员",
                            "fans_cnt": 123456
                          }
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                return path.Contains("/search/tab/v") ? searchJson : "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<User> result = await client.SearchUsersAsync("刘念");

        await Assert.That(result.Items.Count).IsEqualTo(1);
        await Assert.That(result.Items[0].Id).IsEqualTo("3112051666323866");
        await Assert.That(result.Items[0].Name).IsEqualTo("刘念");
        await Assert
            .That(result.Items[0].AvatarUrl)
            .IsEqualTo("https://example.com/avatar-liunian.jpg");
    }

    [Test]
    public async Task TestSearchVideosAsync_ReturnsUnionOfDramaAlbumAndShortVideo()
    {
        const string searchJson = """
            {
              "code": 0,
              "message": "success",
              "search_tabs": [
                {
                  "tab_type": 30,
                  "data": [
                    {
                      "video_data": [
                        {
                          "album_info": {
                            "album_id": 7706480483017690137,
                            "album_id_str": "7706480483017690137",
                            "title": "娇女诡爱畸恋",
                            "intro": "合集简介",
                            "cover": "https://example.com/album-cover.jpg",
                            "episode_cnt": 51
                          }
                        },
                        {
                          "series_id": 7689008778074655806,
                          "series_id_str": "7689008778074655806",
                          "series_title": "独立短视频",
                          "thumb_url": "https://example.com/short-cover.jpg",
                          "content_type": 1001,
                          "duration": 189
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        const string albumJson = """
            {
              "code": 0,
              "message": "success",
              "data": {
                "album_data": {
                  "album_id": 7706480483017690137,
                  "album_id_str": "7706480483017690137",
                  "title": "娇女诡爱畸恋",
                  "cover": "https://example.com/album-cover.jpg",
                  "intro": "合集简介",
                  "episode_cnt": 51,
                  "status": 1,
                  "video_detail_list": [
                    {
                      "series_id": 7706480472527752216,
                      "series_id_str": "7706480472527752216",
                      "series_title": "第1条短视频",
                      "series_cover": "https://example.com/sub1.jpg",
                      "episode_cnt": 1
                    }
                  ]
                }
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/search/tab/v"))
                {
                    return searchJson;
                }
                if (path.Contains("/novel/player/album_detail/v1"))
                {
                    return albumJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<VideoSearchItem> videos = await client.SearchVideosAsync("娇女诡爱畸恋");
        await Assert.That(videos.Items.Count).IsEqualTo(2);

        VideoAlbum? albumHit = videos.Items[0].Value as VideoAlbum;
        ShortVideo? shortHit = videos.Items[1].Value as ShortVideo;
        await Assert.That(albumHit).IsNotNull();
        await Assert.That(shortHit).IsNotNull();
        await Assert.That(albumHit!.Id).IsEqualTo("7706480483017690137");
        await Assert.That(shortHit!.Id).IsEqualTo("7689008778074655806");
        await Assert.That(shortHit.CoverUrl).IsEqualTo("https://example.com/short-cover.jpg");
        await Assert.That(shortHit.Duration).IsEqualTo(TimeSpan.FromSeconds(189));

        VideoAlbumDetails albumDetails = await client.GetVideoAlbumDetailsAsync(albumHit.Id);
        await Assert.That(albumDetails.Album.Id).IsEqualTo("7706480483017690137");
        await Assert.That(albumDetails.Videos.Count).IsEqualTo(1);
        await Assert.That(albumDetails.Videos[0].Id).IsEqualTo("7706480472527752216");
    }

    [Test]
    public async Task TestSearchDiscussionsAndAudiobooksAsync_MapsPostDataAndAudiobook()
    {
        const string discussionJson = """
            {
              "code": 0,
              "message": "success",
              "search_tabs": [
                {
                  "tab_type": 31,
                  "data": [
                    {
                      "post_data": [
                        {
                          "post_id": "7680591687546274366",
                          "title": "安利帖",
                          "pure_content": "很好看！",
                          "reply_cnt": 12,
                          "digg_cnt": 88,
                          "create_time": 1795000000,
                          "cover_url": "https://example.com/post-cover.jpg",
                          "user_info": {
                            "user_id": "1001",
                            "user_name": "追剧达人",
                            "user_avatar": "https://example.com/u1.jpg"
                          },
                          "book_card": []
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        const string audioJson = """
            {
              "code": 0,
              "message": "success",
              "search_tabs": [
                {
                  "tab_type": 2,
                  "data": [
                    {
                      "book_data": [
                        {
                          "book_id": "7102740776311852039",
                          "book_name": "恐怖女人村",
                          "author": "李道长（主播：久界）",
                          "abstract": "悬疑故事",
                          "category": "悬疑灵异",
                          "genre": "4",
                          "book_type": "1",
                          "audio_thumb_uri": "https://example.com/audio.jpg",
                          "score": "7.9",
                          "serial_count": "146",
                          "creation_status": "0"
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string query = req.RequestUri?.Query ?? string.Empty;
                if (query.Contains("tab_type=31"))
                {
                    return discussionJson;
                }
                if (query.Contains("tab_type=2"))
                {
                    return audioJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<Post> posts = await client.SearchPostsAsync("娇女诡爱畸恋");
        await Assert.That(posts.Items.Count).IsEqualTo(1);
        await Assert.That(posts.Items[0].Id).IsEqualTo("7680591687546274366");
        await Assert.That(posts.Items[0].Title).IsEqualTo("安利帖");
        await Assert.That(posts.Items[0].LikeCount).IsEqualTo(88);

        SearchPage<Audiobook> books = await client.SearchAudiobooksAsync("恐怖女人村");
        await Assert.That(books.Items.Count).IsEqualTo(1);
        await Assert.That(books.Items[0].Id).IsEqualTo("7102740776311852039");
        await Assert.That(books.Items[0].CoverUrl).IsEqualTo("https://example.com/audio.jpg");
        await Assert.That(books.Items[0].Status).IsEqualTo(ReleaseStatus.Completed);
    }

    [Test]
    public async Task TestResolveShortVideoMediaAsync_UsesContentType1001Directly()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        const string successJson = """
            {
              "code": 0,
              "message": "请求成功",
              "data": {
                "video_model": "{\"status\":10,\"message\":\"success\",\"version\":3,\"video_id\":\"v02ebeg10000test\",\"video_duration\":60,\"video_list\":[{\"main_url\":\"https://cdn.example.com/short-720p.mp4\",\"backup_url\":\"https://bak.example.com/short-720p.mp4\",\"video_meta\":{\"definition\":\"720p\",\"vwidth\":720,\"vheight\":1280,\"bitrate\":500000,\"size\":1024000,\"codec_type\":\"h264\"}}]}"
              }
            }
            """;

        List<string> videoModelBodies = [];

        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }
                if (path.Contains("/novel/player/video_model/v1/"))
                {
                    videoModelBodies.Add(body ?? string.Empty);
                    return successJson;
                }
                return string.Empty;
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        var media = await client.ResolveShortVideoMediaAsync("7698243408908782616");

        await Assert.That(media.Count).IsEqualTo(2);
        await Assert.That(media[0].Url).IsEqualTo("https://cdn.example.com/short-720p.mp4");
        await Assert.That(videoModelBodies.Count).IsEqualTo(1);
        await Assert.That(videoModelBodies[0].Contains("\"content_type\":1001")).IsTrue();
    }

    [Test]
    public async Task TestResolveShortVideoMediaAsync_FallsBackToMultiVideoModel1001()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        const string multiSuccessJson = """
            {
              "code": 0,
              "message": "请求成功",
              "data": {
                "7706480476139031576": {
                  "video_model": "{\"status\":10,\"message\":\"success\",\"version\":3,\"video_id\":\"v032b2g10005test\",\"video_duration\":157.455,\"video_list\":[{\"main_url\":\"https://cdn.example.com/album-short-1080p.mp4\",\"video_meta\":{\"definition\":\"1080p\",\"vwidth\":1080,\"vheight\":1920,\"bitrate\":756669,\"size\":27981089,\"codec_type\":\"bytevc1\"}}]}"
                }
              }
            }
            """;

        List<(string Path, string Body)> requests = [];

        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }
                if (!path.Contains("/novel/player/"))
                {
                    return string.Empty;
                }
                requests.Add((path, body ?? string.Empty));
                if (path.Contains("/novel/player/multi_video_model/player/v1"))
                {
                    return multiSuccessJson;
                }
                return string.Empty;
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        var media = await client.ResolveShortVideoMediaAsync("7706480476139031576");

        await Assert.That(media.Count).IsEqualTo(1);
        await Assert.That(media[0].Url).IsEqualTo("https://cdn.example.com/album-short-1080p.mp4");
        await Assert.That(media[0].Height).IsEqualTo(1080);
        await Assert.That(requests.Count >= 2).IsTrue();
        await Assert.That(requests[0].Path.Contains("/novel/player/video_model/v1/")).IsTrue();
        await Assert
            .That(requests[^1].Path.Contains("/novel/player/multi_video_model/player/v1"))
            .IsTrue();
        await Assert
            .That(requests[^1].Body.Contains("\"1001\":[\"7706480476139031576\"]"))
            .IsTrue();
        await Assert.That(requests[^1].Body.Contains("\"dr_scene\":\"player\"")).IsTrue();
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestResolveShortVideoMediaAsync_LiveAlbumAndStandalone()
    {
        using CancellationTokenSource timeout =
            PhoenixReadApi.Tests.Common.SharedScenario.CreateTimeout();

        IReadOnlyList<PlaybackMedia> albumShortMedia =
            await PhoenixReadApi.Tests.Common.SharedScenario.Client.ResolveShortVideoMediaAsync(
                "7706480476139031576",
                timeout.Token
            );
        await Assert.That(albumShortMedia.Count > 0).IsTrue();
        foreach (PlaybackMedia media in albumShortMedia)
        {
            await PhoenixReadApi.Tests.Common.SharedScenario.AssertValidPlaybackMedia(media);
        }

        IReadOnlyList<PlaybackMedia> standaloneShortMedia =
            await PhoenixReadApi.Tests.Common.SharedScenario.Client.ResolveShortVideoMediaAsync(
                "7602144106122333246",
                timeout.Token
            );
        await Assert.That(standaloneShortMedia.Count > 0).IsTrue();
        foreach (PlaybackMedia media in standaloneShortMedia)
        {
            await PhoenixReadApi.Tests.Common.SharedScenario.AssertValidPlaybackMedia(media);
        }
    }

    [Test]
    public async Task TestHistoryNovelAudiobookAndBatchDelete_MapsAndSerializesCorrectly()
    {
        const string novelHistoryJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "data_list": [
                  {
                    "book_id": 7486750519621323800,
                    "book_type": 0,
                    "genre_type": 0,
                    "chapter_index": 68,
                    "vid_index": 3,
                    "read_timestamp_ms": 1795697177905
                  },
                  {
                    "book_id": 7680864609909083198,
                    "book_type": 0,
                    "genre_type": 110,
                    "read_timestamp_ms": 1795697095579
                  }
                ],
                "next_offset": 2,
                "has_more": false,
                "total": 2
              }
            }
            """;

        const string audioHistoryJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "data_list": [
                  {
                    "book_id": 7359167683255880728,
                    "book_type": 1,
                    "listen_book_id": "7450063007658298393",
                    "chapter_index": 12,
                    "read_timestamp_ms": 1795697300917
                  }
                ],
                "next_offset": 1,
                "has_more": false,
                "total": 1
              }
            }
            """;

        const string deleteSuccessJson =
            """{"code":0,"message":"SUCCESS","data":{"update_fail_datas":[]}}""";

        string? capturedDeleteBody = null;

        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                string query = req.RequestUri?.Query ?? string.Empty;
                if (path.Contains("/read_history/list/v"))
                {
                    if (query.Contains("book_type=0"))
                    {
                        return novelHistoryJson;
                    }

                    if (query.Contains("book_type=1"))
                    {
                        return audioHistoryJson;
                    }
                }
                if (path.Contains("/read_history/update/v"))
                {
                    capturedDeleteBody = body;
                    return deleteSuccessJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        var bookPage = await client.GetBookHistoryAsync();
        await Assert.That(bookPage.Items.Count).IsEqualTo(2);
        await Assert
            .That((bookPage.Items[0].Target.Value as Novel)?.Id)
            .IsEqualTo("7486750519621323800");
        await Assert.That(bookPage.Items[0].EpisodeNumber).IsEqualTo(0);
        await Assert.That(bookPage.Items[0].ChapterIndex).IsEqualTo(68);
        await Assert
            .That((bookPage.Items[1].Target.Value as Comic)?.Id)
            .IsEqualTo("7680864609909083198");
        await Assert.That(bookPage.Items[1].EpisodeNumber).IsEqualTo(0);
        await Assert.That(bookPage.Items[1].ChapterIndex).IsEqualTo(0);

        var audioPage = await client.GetAudiobookHistoryAsync();
        await Assert.That(audioPage.Items.Count).IsEqualTo(1);
        await Assert.That(audioPage.Items[0].Target.Id).IsEqualTo("7359167683255880728");
        await Assert.That(audioPage.Items[0].EpisodeNumber).IsEqualTo(0);
        await Assert.That(audioPage.Items[0].ChapterIndex).IsEqualTo(12);

        PhoenixOperationResult delResult = await client.DeleteHistoryAsync([
            HistoryDeleteEntry.FromDrama("7605917652308986904"),
            HistoryDeleteEntry.FromItem(audioPage.Items[0]),
            HistoryDeleteEntry.FromPost("7684461338474578456"),
        ]);
        await Assert.That(delResult.Succeeded).IsTrue();
        await Assert.That(capturedDeleteBody).IsNotNull();
        await Assert.That(capturedDeleteBody!.Contains("\"book_type\":2")).IsTrue();
        await Assert.That(capturedDeleteBody.Contains("\"book_type\":1")).IsTrue();
        await Assert.That(capturedDeleteBody.Contains("\"listen_book_id\"")).IsFalse();
        await Assert.That(capturedDeleteBody.Contains("\"book_type\":5")).IsTrue();

        capturedDeleteBody = null;
        await client.DeleteHistoryAsync([
            HistoryDeleteEntry.FromAudiobook(audioPage.Items[0].Target.Id),
        ]);
        await Assert.That(capturedDeleteBody).IsNotNull();
        await Assert.That(capturedDeleteBody!.Contains("\"listen_book_id\"")).IsFalse();

        // 直接删除 HistoryItem<BookHistoryItem>（小说与漫画联合类型）
        capturedDeleteBody = null;
        await client.DeleteHistoryAsync(bookPage.Items[0]);
        await Assert.That(capturedDeleteBody).IsNotNull();
        await Assert.That(capturedDeleteBody!.Contains("7486750519621323800")).IsTrue();
        await Assert.That(capturedDeleteBody.Contains("\"book_type\":0")).IsTrue();

        capturedDeleteBody = null;
        await client.DeleteHistoryAsync(bookPage.Items[1]);
        await Assert.That(capturedDeleteBody).IsNotNull();
        await Assert.That(capturedDeleteBody!.Contains("7680864609909083198")).IsTrue();
        await Assert.That(capturedDeleteBody.Contains("\"book_type\":0")).IsTrue();
    }

    [Test]
    public async Task TestGetProgressAsync_SingleQueryMatchesContentTypeAndTargetId()
    {
        const string mixedJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": [
                {
                  "book_id": "7414011485757639704",
                  "book_type": 0,
                  "item_id": "7414011725348864536",
                  "title": "第1章"
                }
              ],
              "video_data": [
                {
                  "series_id": "7707621265934126142",
                  "book_type": 2,
                  "vid": "7707623348863241278",
                  "vid_index": 3,
                  "current_play_time": 12000,
                  "current_total_time": 90000
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
                req.RequestUri?.AbsolutePath == "/reading/bookapi/read_progress/get/v"
                    ? mixedJson
                    : "{}"
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        ProgressRecord? drama = await client.GetProgressAsync(
            ProgressQuery.FromDrama("hongguo:7707621265934126142")
        );
        await Assert.That(drama).IsNotNull();
        await Assert.That(drama!.ContentType).IsEqualTo(PhoenixContentType.Drama);
        await Assert.That(drama.TargetId).IsEqualTo("7707621265934126142");
        await Assert.That(drama.VideoId).IsEqualTo("7707623348863241278");
        await Assert.That(drama.EpisodeNumber).IsEqualTo(3);

        ProgressRecord? leadingZero = await client.GetProgressAsync(
            ProgressQuery.FromDrama("007707621265934126142")
        );
        await Assert.That(leadingZero).IsNotNull();
        await Assert.That(leadingZero!.TargetId).IsEqualTo("7707621265934126142");

        ProgressRecord? missing = await client.GetProgressAsync(
            ProgressQuery.FromShortVideo("7799999999999999999")
        );
        await Assert.That(missing).IsNull();

        await Assert
            .That(async () =>
                await client.GetProgressAsync(ProgressQuery.FromNovel("9223372036854775808"))
            )
            .Throws<ArgumentException>();
        await Assert
            .That(async () =>
                await client.GetProgressAsync([
                    ProgressQuery.FromNovel("12345678901234567890123456789012"),
                ])
            )
            .Throws<ArgumentException>();
        await Assert
            .That(async () =>
                await client.ReportHistoryAsync(HistoryUpdate.FromNovel("9223372036854775808"))
            )
            .Throws<ArgumentException>();
        await Assert
            .That(async () =>
                await client.DeleteHistoryAsync([
                    HistoryDeleteEntry.FromNovel("9223372036854775808"),
                ])
            )
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task ShortVideoDanmakuAndPostShortVideoCommentActions_BuildExpectedPayloads()
    {
        const string danmakuListJson = """
            {
              "code": 0,
              "message": "success",
              "data": {
                "data_list": [
                  {
                    "comment": {
                      "comment_id": "7712450675655525144",
                      "common": {
                        "group_id": "7706480472527752216",
                        "status": "1",
                        "content": { "text": "哈哈哈[笑]" }
                      },
                      "expand": { "offset_time": 42121 }
                    }
                  }
                ],
                "list_info": {
                  "total": 1,
                  "cursor": { "danmaku_count": 1, "end_offset_time": 60000 }
                },
                "extra": { "next_query_danmaku_list_time": 60000 }
              }
            }
            """;

        const string addCommentJson =
            """{"code":0,"message":"success","data":{"comment_info":{"comment_id":"7712448761013797694"}}}""";
        const string addReplyJson =
            """{"code":0,"message":"success","data":{"reply":{"reply_id":"7712451462601130776"}}}""";
        const string okJson = """{"code":0,"message":"success","data":{}}""";

        List<(string Path, string Body)> requests = [];

        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                // 只记录评论接口，排除校时等附带请求。
                if (!path.StartsWith("/novel/commentapi/", StringComparison.Ordinal))
                {
                    return okJson;
                }
                requests.Add((path, body ?? string.Empty));
                if (path.Contains("/comment/list/"))
                {
                    return danmakuListJson;
                }

                if (path.Contains("/comment/add/"))
                {
                    return addCommentJson;
                }

                if (path.Contains("/reply/add/"))
                {
                    return addReplyJson;
                }

                return okJson;
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        DanmakuPage dmPage = await client.GetShortVideoDanmakuAsync(
            "7706480472527752216",
            0,
            60000
        );
        await Assert.That(dmPage.Items.Count).IsEqualTo(1);
        await Assert.That(dmPage.Items[0].Id).IsEqualTo("7712450675655525144");
        await Assert.That(dmPage.Items[0].OffsetMs).IsEqualTo(42121);

        DanmakuItem sendDm = await client.SendShortVideoDanmakuAsync(
            "7706480472527752216",
            "test dm",
            42121
        );
        await Assert.That(sendDm.Id).IsEqualTo("7712448761013797694");
        await Assert.That(sendDm.Text).IsEqualTo("test dm");
        await Assert.That(sendDm.OffsetMs).IsEqualTo(42121);

        CommentTarget svTarget = CommentTarget.FromShortVideo("7706480472527752216");
        Comment sendSvComment = await client.SendCommentAsync(svTarget, "sv cmt");
        await Assert.That(sendSvComment.Id).IsEqualTo("7712448761013797694");
        await Assert.That(sendSvComment.Text).IsEqualTo("sv cmt");

        CommentReply sendSvReply = await client.SendCommentReplyAsync(
            svTarget,
            "7712448761013797694",
            "sv reply"
        );
        await Assert.That(sendSvReply.Id).IsEqualTo("7712451462601130776");
        await Assert.That(sendSvReply.Text).IsEqualTo("sv reply");

        await client.DeleteReplyAsync(svTarget, "7712451462601130776");
        await client.DeleteCommentAsync(svTarget, "7712448761013797694");

        CommentTarget postTarget = CommentTarget.FromPost("7491964240782246425");
        Comment sendPostComment = await client.SendCommentAsync(postTarget, "post cmt");
        await Assert.That(sendPostComment.Id).IsEqualTo("7712448761013797694");

        CommentReply sendPostReply = await client.SendCommentReplyAsync(
            postTarget,
            "7712448761013797694",
            "post reply"
        );
        await Assert.That(sendPostReply.Id).IsEqualTo("7712451462601130776");

        await client.DeleteReplyAsync(postTarget, "7712451462601130776");
        await client.DeleteCommentAsync(postTarget, "7712448761013797694");

        await Assert.That(requests.Count).IsEqualTo(10);
        await Assert.That(requests[1].Body.Contains("\"offset\":42121")).IsTrue();
        await Assert.That(requests[1].Body.Contains("\"data_type\":20")).IsTrue();
        await Assert.That(requests[2].Body.Contains("\"group_type\":1")).IsTrue();
        await Assert.That(requests[2].Body.Contains("\"data_type\":4")).IsTrue();
        await Assert.That(requests[3].Body.Contains("\"commit_source\":9")).IsTrue();
        await Assert.That(requests[4].Body.Contains("\"data_type\":9")).IsTrue();
        await Assert.That(requests[4].Body.Contains("\"service_id\":4")).IsTrue();
        await Assert.That(requests[6].Body.Contains("\"group_type\":3")).IsTrue();
        await Assert.That(requests[6].Body.Contains("\"data_type\":11")).IsTrue();
        await Assert.That(requests[7].Body.Contains("\"commit_source\":11")).IsTrue();
        await Assert.That(requests[8].Body.Contains("\"data_type\":9")).IsTrue();
        await Assert.That(requests[8].Body.Contains("\"service_id\":11")).IsTrue();
        await Assert.That(requests[9].Body.Contains("\"data_type\":4")).IsTrue();
        await Assert.That(requests[9].Body.Contains("\"service_id\":11")).IsTrue();
    }

    [Test]
    public async Task ShortVideoAlbumAndPostFavoriteLike_BuildExpectedPayloads()
    {
        const string okJson = """{"code":0,"message":"SUCCESS","data":{}}""";
        List<(string Path, string Body)> requests = [];

        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (
                    path.Contains("/bookshelf/video/update/v")
                    || path.Contains("/articleapi/do_action/v1/")
                    || path.Contains("/bookshelf/add/v")
                    || path.Contains("/bookshelf/delete/v")
                )
                {
                    requests.Add((path, body ?? string.Empty));
                }
                return okJson;
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await client.SetFavoriteAsync(FavoriteTarget.FromShortVideo("7711744740370156569"), true);
        await client.SetFavoriteAsync(FavoriteTarget.FromShortVideo("7711744740370156569"), false);
        await client.SetFavoriteAsync(FavoriteTarget.FromVideoAlbum("7706480483017690137"), true);
        await client.SetFavoriteAsync(FavoriteTarget.FromVideoAlbum("7706480483017690137"), false);
        await client.SetFavoriteAsync(FavoriteTarget.FromPost("7679289401964298776"), true);
        await client.SetFavoriteAsync(FavoriteTarget.FromPost("7679289401964298776"), false);
        await client.SetFavoriteAsync(FavoriteTarget.FromAudiobook("7259706204455373885"), true);
        await client.SetFavoriteAsync(FavoriteTarget.FromAudiobook("7181811308424072249"), false);
        await client.SetFavoriteAsync(FavoriteTarget.FromNovel("7414011485757639704"), true);
        await client.SetFavoriteAsync(FavoriteTarget.FromNovel("7414011485757639704"), false);
        await client.SetShortVideoLikeAsync("7711744740370156569", true);
        await client.SetShortVideoLikeAsync("7711744740370156569", false);
        await client.SetPostLikeAsync("7679289401964298776", true);
        await client.SetPostLikeAsync("7679289401964298776", false);

        await Assert.That(requests[0].Path.Contains("/bookshelf/video/update/v")).IsTrue();
        await Assert.That(requests[0].Body.Contains("\"book_type\":4")).IsTrue();
        await Assert.That(requests[0].Body.Contains("\"video_shelf_operate_type\":0")).IsTrue();
        await Assert.That(requests[1].Body.Contains("\"video_shelf_operate_type\":1")).IsTrue();

        await Assert.That(requests[2].Body.Contains("\"book_type\":3")).IsTrue();
        await Assert.That(requests[2].Body.Contains("\"video_shelf_operate_type\":0")).IsTrue();
        await Assert.That(requests[3].Body.Contains("\"video_shelf_operate_type\":1")).IsTrue();

        await Assert.That(requests[6].Path.Contains("/bookshelf/add/v")).IsTrue();
        await Assert.That(requests[6].Body.Contains("\"book_type\":1")).IsTrue();
        await Assert.That(requests[7].Path.Contains("/bookshelf/delete/v")).IsTrue();
        await Assert.That(requests[7].Body.Contains("\"book_type\":1")).IsTrue();
        await Assert.That(requests[8].Path.Contains("/bookshelf/add/v")).IsTrue();
        await Assert.That(requests[8].Body.Contains("\"book_type\":0")).IsTrue();
        await Assert.That(requests[9].Path.Contains("/bookshelf/delete/v")).IsTrue();

        await Assert.That(requests[4].Path.Contains("/articleapi/do_action/v1/")).IsTrue();
        await Assert.That(requests[4].Body.Contains("\"object_type\":16")).IsTrue();
        await Assert.That(requests[4].Body.Contains("\"action_type\":25")).IsTrue();
        await Assert.That(requests[5].Body.Contains("\"action_type\":26")).IsTrue();

        await Assert.That(requests[10].Body.Contains("\"object_type\":10")).IsTrue();
        await Assert.That(requests[10].Body.Contains("\"action_type\":3")).IsTrue();
        await Assert.That(requests[11].Body.Contains("\"action_type\":4")).IsTrue();

        await Assert.That(requests[12].Body.Contains("\"object_type\":16")).IsTrue();
        await Assert.That(requests[12].Body.Contains("\"action_type\":3")).IsTrue();
        await Assert.That(requests[13].Body.Contains("\"action_type\":4")).IsTrue();
    }

    [Test]
    public async Task GetBookVideoAndPostFavorites_MapExpectedTypes()
    {
        const string bookShelfJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "book_shelf_info_all": [
                  { "book_id": "7414011485757639704", "book_type": 0, "serial_count": "515", "tags": "历史古代,穿越" },
                  { "book_id": "7181811308424072249", "book_type": 1, "serial_count": "471", "tags": "宫斗宅斗,古代言情" }
                ],
                "limit": 2000
              }
            }
            """;

        const string videoShelfJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "video_shelf_info": [
                  { "series_id": "7666132887825042494", "book_type": 4 },
                  { "series_id": "7706480483017690137", "book_type": 3 },
                  { "series_id": "7683879553894190105", "book_type": 2 }
                ],
                "max_bookshelf_cnt": 10000
              }
            }
            """;

        const string postFavoriteJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "topic_booklist": [
                  {
                    "booklist_id": "7712163266184757785",
                    "topic_title": "测试图文标题",
                    "postdata": {
                      "post_id": "7712163266184757785",
                      "title": "测试图文标题",
                      "pure_content": "正文内容",
                      "digg_cnt": 12,
                      "reply_cnt": 3
                    }
                  }
                ],
                "has_more": false,
                "next_offset": 1
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/bookshelf/list/v"))
                {
                    return bookShelfJson;
                }

                if (path.Contains("/bookshelf/video/list/v"))
                {
                    return videoShelfJson;
                }

                if (path.Contains("/ugc/booklist/get/v"))
                {
                    return postFavoriteJson;
                }

                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        IReadOnlyList<Novel> novels = await client.GetNovelFavoritesAsync();
        await Assert.That(novels.Count).IsEqualTo(1);
        await Assert.That(novels[0].Id).IsEqualTo("7414011485757639704");
        await Assert.That(novels[0].ChapterCount).IsEqualTo(515);

        IReadOnlyList<Audiobook> audiobooks = await client.GetAudiobookFavoritesAsync();
        await Assert.That(audiobooks.Count).IsEqualTo(1);
        await Assert.That(audiobooks[0].Id).IsEqualTo("7181811308424072249");

        IReadOnlyList<ShortVideo> shortVideos = await client.GetShortVideoFavoritesAsync();
        await Assert.That(shortVideos.Count).IsEqualTo(1);
        await Assert.That(shortVideos[0].Id).IsEqualTo("7666132887825042494");

        IReadOnlyList<VideoAlbum> albums = await client.GetVideoAlbumFavoritesAsync();
        await Assert.That(albums.Count).IsEqualTo(1);
        await Assert.That(albums[0].Id).IsEqualTo("7706480483017690137");

        IReadOnlyList<Drama> dramas = await client.GetDramaFavoritesAsync();
        await Assert.That(dramas.Count).IsEqualTo(1);
        await Assert.That(dramas[0].Id).IsEqualTo("7683879553894190105");

        PostFavoritePage posts = await client.GetPostFavoritesAsync();
        await Assert.That(posts.Items.Count).IsEqualTo(1);
        await Assert.That(posts.Items[0].Id).IsEqualTo("7712163266184757785");
        await Assert.That(posts.Items[0].Title).IsEqualTo("测试图文标题");
        await Assert.That(posts.NextOffset).IsEqualTo(1);
        await Assert.That(posts.HasMore).IsFalse();
    }

    [Test]
    public async Task DramaRecommendationsGuessYouLikeAndPlaybackEnd_MapExpectedTypes()
    {
        const string planRelatedJson = """
            {
              "code": "0",
              "message": "SUCCESS",
              "session_id": "sess_plan",
              "data": [
                {
                  "cell_id_str": "7511643039589220414",
                  "show_type": 547,
                  "cell_name": "相关作品",
                  "video_data": [
                    { "series_id": "7593750960325790745", "title": "一品布衣2：烽火篇", "episode_cnt": 80 }
                  ],
                  "book_data": [
                    { "book_id": "7111111111111111111", "book_name": "一品布衣原著", "author": "作者A" }
                  ]
                },
                {
                  "cell_id_str": "6975711477277655048",
                  "show_type": 506,
                  "cell_name": "猜你喜欢",
                  "next_offset": 9,
                  "has_more": true,
                  "cell_data": [
                    {
                      "show_type": 557,
                      "post_data": [
                        { "post_id": "7697469523196330520", "title": "双列图文", "pure_content": "图文正文" }
                      ]
                    },
                    {
                      "show_type": 507,
                      "video_data": [
                        { "series_id": "7533152947274796056", "title": "双列短剧A", "episode_cnt": 60 }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        const string cellChangeJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "has_more": false,
                "next_offset": 18,
                "session_id": "sess_next",
                "cell_view": {
                  "cell_id_str": "6975711477277655048",
                  "show_type": 506,
                  "cell_name": "猜你喜欢",
                  "cell_data": [
                    {
                      "show_type": 507,
                      "video_data": [
                        { "series_id": "7527615368282508350", "title": "翻页短剧B", "episode_cnt": 50 }
                      ]
                    }
                  ]
                }
              }
            }
            """;

        const string playbackEndJson = """
            {
              "code": "0",
              "message": "SUCCESS",
              "data": [
                {
                  "show_type": 616,
                  "video_data": [
                    { "series_id": "7697682916310010905", "title": "备用联系人（完）", "episode_cnt": 70 }
                  ]
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                string query = req.RequestUri?.Query ?? string.Empty;
                if (path.Contains("/bookmall/cell/change/"))
                {
                    return cellChangeJson;
                }

                if (path.Contains("/plan/v") && query.Contains("detail_page_more_related"))
                {
                    return planRelatedJson;
                }

                if (path.Contains("/plan/v") && query.Contains("series_end_"))
                {
                    return playbackEndJson;
                }

                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        IReadOnlyList<RelatedWorkItem> related = await client.GetDramaRelatedWorksAsync(
            "7527125460430375961"
        );
        await Assert.That(related.Count).IsEqualTo(2);
        await Assert.That((related[0].Value as Drama)?.Id).IsEqualTo("7593750960325790745");
        await Assert.That((related[1].Value as Novel)?.Id).IsEqualTo("7111111111111111111");

        RecommendationFeedPage page1 = await client.GetDramaGuessYouLikeAsync(
            "7527125460430375961"
        );
        await Assert.That(page1.CellId).IsEqualTo("6975711477277655048");
        await Assert.That(page1.NextOffset).IsEqualTo(9);
        await Assert.That(page1.HasMore).IsTrue();
        await Assert.That(page1.Items.Count).IsEqualTo(2);
        await Assert.That((page1.Items[0].Value as Post)?.Id).IsEqualTo("7697469523196330520");
        await Assert.That((page1.Items[1].Value as Drama)?.Id).IsEqualTo("7533152947274796056");

        RecommendationFeedPage page2 = await client.GetDramaGuessYouLikeAsync(
            "7527125460430375961",
            page1.NextOffset,
            page1.CellId,
            page1.SessionId
        );
        await Assert.That(page2.HasMore).IsFalse();
        await Assert.That(page2.NextOffset).IsEqualTo(18);
        await Assert.That((page2.Items[0].Value as Drama)?.Id).IsEqualTo("7527615368282508350");

        Drama? endDrama = await client.GetPlaybackEndRecommendationAsync(
            "7706480483017690137",
            isVideoAlbum: true
        );
        await Assert.That(endDrama?.Id).IsEqualTo("7697682916310010905");
    }

    [Test]
    public async Task HistoryAndProgressReporting_SendExpectedPayloadsAndMapAccumulatedTime()
    {
        List<(string Path, string? Body)> requests = [];
        const string historyListJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "data_list": [
                  {
                    "id": "h1",
                    "book_id_str": "7707621265934126142",
                    "vid": "7707623348863241278",
                    "vid_index": 4,
                    "title": "测试短剧",
                    "current_play_position": 10168,
                    "player_accumulate_total_time": 143986,
                    "duration": 180000
                  }
                ],
                "total": 1,
                "next_offset": 1,
                "has_more": false
              }
            }
            """;

        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                requests.Add((path, body));
                if (path.Contains("/read_history/list/v"))
                {
                    return historyListJson;
                }

                return """{"code":0,"message":"SUCCESS","data":[]}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        HistoryPage<Drama> history = await client.GetDramaHistoryAsync();
        await Assert.That(history.Items.Count).IsEqualTo(1);
        await Assert.That(history.Items[0].CurrentPositionMs).IsEqualTo(10168);
        await Assert.That(history.Items[0].AccumulatedPlayTimeMs).IsEqualTo(143986);

        await client.ReportHistoryAsync([
            HistoryUpdate.FromDrama("7707621265934126142", "7707623346887740478", 3, 14075, 51375),
            HistoryUpdate.FromVideoAlbum(
                "7706480483017690137",
                "7712411168840633406",
                56,
                8345,
                71381
            ),
            HistoryUpdate.FromShortVideo("7705807590516608024", 100, 5025),
            HistoryUpdate.FromPost("7712163266184757785"),
            HistoryUpdate.FromNovel("7414011485757639704", 2),
            HistoryUpdate.FromAudiobook("7181811308424072249", "7259706204455373885", 1),
        ]);

        await client.ReportProgressAsync([
            ProgressUpdate.FromNovel(
                "7414011485757639704",
                "7414011725348864536",
                pageIndex: 7,
                pageProgressRate: 0.0011f,
                chapterProgressPercent: "26.1334",
                overallProgressRate: "0.0019",
                paragraphId: "44",
                paragraphOffset: 0,
                position: new ReadingPosition
                {
                    StartContainerIndex = 44,
                    StartElementIndex = 0,
                    StartElementOffset = 0,
                }
            ),
            ProgressUpdate.FromAudiobook(
                "7259706204455373885",
                "7283088135259491390",
                3200,
                "0",
                "0.003"
            ),
            ProgressUpdate.FromDrama("7707621265934126142", "7707623348863241278", 10168, 143986),
            ProgressUpdate.FromVideoAlbum(
                "7706480483017690137",
                "7712411168714804286",
                5441,
                685625
            ),
            ProgressUpdate.FromShortVideo("7705807590516608024", 100, 5025),
        ]);

        await Assert
            .That(async () =>
            {
                await client.ReportProgressAsync(
                    new ProgressUpdate
                    {
                        ContentType = PhoenixContentType.Post,
                        TargetId = "7712163266184757785",
                    }
                );
            })
            .Throws<ArgumentOutOfRangeException>();

        (string Path, string? Body) historyReq = requests.Single(r =>
            r.Path.EndsWith("/read_history/update/v", StringComparison.Ordinal)
        );
        await Assert.That(historyReq.Body).Contains("\"book_type\":3");
        await Assert.That(historyReq.Body).Contains("\"listen_book_id\":\"7259706204455373885\"");
        await Assert.That(historyReq.Body).Contains("\"chapter_index\":2");

        (string Path, string? Body) progressReq = requests.Single(r =>
            r.Path.EndsWith("/read_progress/upload/v", StringComparison.Ordinal)
        );
        await Assert.That(progressReq.Body).Contains("\"books\":[");
        await Assert.That(progressReq.Body).Contains("\"start_container_index\":44");
        await Assert.That(progressReq.Body).Contains("\"player_cumulative_total_duration\":143986");
    }

    [Test]
    public async Task SearchBooks_GetComicFavorites_AndGetProgress_MapExpectedTypes()
    {
        const string searchBooksJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "search_tabs": [
                {
                  "tab_type": "1",
                  "data": [
                    {
                      "book_data": [
                        {
                          "book_id": "7181811308424072249",
                          "book_name": "请君入我怀",
                          "genre": "0",
                          "genre_type": 0,
                          "book_type": "0",
                          "creation_status": "0",
                          "audio_thumb_uri": "https://example.com/novel-audio-thumb.png"
                        },
                        {
                          "book_id": "7680864609909083198",
                          "book_name": "请君入我怀漫画",
                          "genre": "1",
                          "genre_type": 110,
                          "book_type": "0",
                          "creation_status": "1",
                          "audio_thumb_uri": "https://example.com/comic-thumb.png"
                        },
                        {
                          "book_id": "7259706204455373885",
                          "book_name": "和离当天有声版",
                          "genre": "4",
                          "genre_type": 1,
                          "book_type": "1",
                          "creation_status": "2",
                          "audio_thumb_uri": "https://example.com/audio-thumb.png"
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        const string shelfJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "book_shelf_info_all": [
                  { "book_id": "7414011485757639704", "book_type": 0, "genre_type": 0, "serial_count": "515" },
                  { "book_id": "7680864609909083198", "book_type": 0, "genre_type": 110, "serial_count": "48" },
                  { "book_id": "7181811308424072249", "book_type": 1, "genre_type": 1, "serial_count": "471" }
                ]
              }
            }
            """;

        const string progressGetJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": [
                {
                  "book_id": "7414011485757639704",
                  "book_type": "0",
                  "genre_type": "0",
                  "item_id": "7414011725348864536",
                  "title": "第1章 魂瓶",
                  "real_chapter_order": "1",
                  "page_progress_rate": "0.0011",
                  "progress_rate": "0.0019",
                  "paragraph_id": "44",
                  "paragraph_offset": "0",
                  "progress_pos_info_v2": {
                    "start_container_index": 44,
                    "start_element_index": 0,
                    "start_element_offset": 0
                  },
                  "read_timestamp_ms": "1795783728431"
                }
              ],
              "video_data": [
                {
                  "series_id": "7706480483017690137",
                  "vid": "7712411168609946686",
                  "vid_index": 56,
                  "last_watch_time": 1795878892370,
                  "current_play_time": 0,
                  "current_total_time": 93000,
                  "book_type": 3,
                  "player_cumulative_total_duration": 710597
                }
              ]
            }
            """;

        string? capturedProgressGetBody = null;
        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/search/tab/v"))
                {
                    return searchBooksJson;
                }
                if (path.Contains("/bookshelf/list/v"))
                {
                    return shelfJson;
                }
                if (path.Contains("/read_progress/get/v"))
                {
                    capturedProgressGetBody = body;
                    return progressGetJson;
                }
                return """{"code":0,"message":"SUCCESS"}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<BookSearchItem> books = await client.SearchBooksAsync("请君入我怀");
        await Assert.That(books.Items.Count).IsEqualTo(3);
        await Assert.That((books.Items[0].Value as Novel)?.Id).IsEqualTo("7181811308424072249");
        await Assert
            .That((books.Items[0].Value as Novel)?.Status)
            .IsEqualTo(ReleaseStatus.Completed);
        await Assert.That((books.Items[0].Value as Novel)?.StatusText).IsEqualTo("已完结");
        await Assert.That((books.Items[1].Value as Comic)?.Id).IsEqualTo("7680864609909083198");
        await Assert.That((books.Items[1].Value as Comic)?.Status).IsEqualTo(ReleaseStatus.Ongoing);
        await Assert.That((books.Items[1].Value as Comic)?.StatusText).IsEqualTo("连载中");
        await Assert.That((books.Items[2].Value as Audiobook)?.Id).IsEqualTo("7259706204455373885");
        await Assert
            .That((books.Items[2].Value as Audiobook)?.Status)
            .IsEqualTo(ReleaseStatus.Completed);
        await Assert.That((books.Items[2].Value as Audiobook)?.StatusText).IsEqualTo("已完结");

        IReadOnlyList<Novel> novelFavs = await client.GetNovelFavoritesAsync();
        IReadOnlyList<Comic> comicFavs = await client.GetComicFavoritesAsync();
        await Assert.That(novelFavs.Count).IsEqualTo(1);
        await Assert.That(novelFavs[0].Id).IsEqualTo("7414011485757639704");
        await Assert.That(comicFavs.Count).IsEqualTo(1);
        await Assert.That(comicFavs[0].Id).IsEqualTo("7680864609909083198");

        IReadOnlyList<ProgressRecord> records = await client.GetProgressAsync([
            ProgressQuery.FromNovel("7414011485757639704"),
            ProgressQuery.FromVideoAlbum("7706480483017690137"),
        ]);
        await Assert.That(capturedProgressGetBody).Contains("\"0\":[7414011485757639704]");
        await Assert.That(capturedProgressGetBody).Contains("\"3\":[7706480483017690137]");
        await Assert.That(records.Count).IsEqualTo(2);
        await Assert.That(records[0].ContentType).IsEqualTo(PhoenixContentType.Book);
        await Assert.That(records[0].Position?.StartContainerIndex).IsEqualTo(44);
        await Assert.That(records[1].ContentType).IsEqualTo(PhoenixContentType.VideoAlbum);
        await Assert.That(records[1].AccumulatedPlayTimeMs).IsEqualTo(710597);
    }

    [Test]
    public async Task GetUserProfile_NormalUserWithNullBoolFields_MapsNameAndCanFollow()
    {
        const string ugcProfileJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "ugc_user": {
                  "user_id": "1532048522099843",
                  "base_info": {
                    "user_id": "1532048522099843",
                    "user_name": "请君入我怀",
                    "user_avatar": "https://example.com/avatar.jpg",
                    "biz_user_id": "129972723716"
                  },
                  "user_tag": {
                    "is_blue_vip": null,
                    "user_title_info": null,
                    "creator_types_full": null
                  },
                  "user_relation": {
                    "can_follow": null,
                    "relation_type": 0,
                    "fans_num": 2,
                    "follow_user_num": 1,
                    "recv_digged_count": 3
                  }
                }
              }
            }
            """;

        const string commentProfileJson = """
            {
              "code": 0,
              "message": "请求成功",
              "data": {
                "common_list_info": {
                  "cursor": "",
                  "has_more": false
                },
                "tabs": []
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/reading/user/profile/get/v1/"))
                {
                    return ugcProfileJson;
                }
                if (path.Contains("/novel/commentapi/user/profile/"))
                {
                    return commentProfileJson;
                }
                return """{"code":0,"message":"SUCCESS","data":{}}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        UserProfile profile = await client.GetUserProfileAsync("1532048522099843");
        await Assert.That(profile.User.Id).IsEqualTo("1532048522099843");
        await Assert.That(profile.User.Name).IsEqualTo("请君入我怀");
        await Assert.That(profile.HongguoId).IsEqualTo("129972723716");
        await Assert.That(profile.IsVerified).IsFalse();
        await Assert.That(profile.CanFollow).IsTrue();
        await Assert.That(profile.FollowerCount).IsEqualTo(2);
    }

    [Test]
    public async Task GetLikes_AndRelatedWorksUpcoming_MapExpectedTypes()
    {
        const string likesJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "mixed_data_list": [
                  {
                    "data_type": 35,
                    "video_category_type": "pugc_album_video",
                    "video_detail_info": {
                      "video_detail_info": {
                        "series_id": 7706480472527752216,
                        "related_album_id": 7706480483017690137,
                        "series_title": "娇女诡爱畸恋第1集",
                        "ugc_user_info": {
                          "user_id": "4320455320409872",
                          "base_info": { "user_id": "4320455320409872", "user_name": "大橘AIGC" }
                        }
                      }
                    }
                  },
                  {
                    "data_type": 35,
                    "video_category_type": "",
                    "video_detail_info": {
                      "video_detail_info": {
                        "series_id": 7666132887825042494,
                        "series_title": "独立短视频",
                        "duration": 34
                      }
                    }
                  },
                  {
                    "data_type": 30,
                    "video_data": {
                      "vid": "7484637255500319769",
                      "vid_index": 5,
                      "series_id": "7484566994277125145",
                      "user_digg_timestamp_ms": 1795085785000,
                      "video_detail": {
                        "series_id": "7484566994277125145",
                        "series_title": "请君入我怀",
                        "series_status": "1"
                      }
                    }
                  },
                  {
                    "data_type": 32,
                    "post_data": {
                      "post_id": "7684461338474578456",
                      "content": "图文动态"
                    }
                  }
                ],
                "count": 4,
                "next_offset": 4,
                "has_more": false
              }
            }
            """;

        const string planJson = """
            {
              "code": 0,
              "data": [
                {
                  "show_type": 547,
                  "video_data": [
                    {
                      "series_id": "7712340773420682264",
                      "title": "我自昆仑下山来第二季",
                      "content_type": 1007,
                      "episode_cnt": 0,
                      "video_detail": { "status": 0 },
                      "sub_title_list": [
                        { "content": "预告" },
                        { "content": "16.7万人已预约" }
                      ],
                      "subscribe_item": { "item_id": 7712340773420682264 }
                    }
                  ]
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/ugc/action/mget/v"))
                {
                    return likesJson;
                }
                if (path.Contains("/bookapi/plan/v1/"))
                {
                    return planJson;
                }
                return """{"code":0,"message":"SUCCESS","data":{}}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        LikePage likes = await client.GetLikesAsync();
        await Assert.That(likes.Items.Count).IsEqualTo(4);
        await Assert
            .That((likes.Items[0].Target.Value as VideoAlbum)?.Id)
            .IsEqualTo("7706480483017690137");
        await Assert.That(likes.Items[0].VideoId).IsEqualTo("7706480472527752216");
        await Assert
            .That((likes.Items[0].Target.Value as VideoAlbum)?.Author.Name)
            .IsEqualTo("大橘AIGC");
        await Assert
            .That((likes.Items[1].Target.Value as ShortVideo)?.Id)
            .IsEqualTo("7666132887825042494");
        await Assert
            .That((likes.Items[2].Target.Value as Drama)?.Id)
            .IsEqualTo("7484566994277125145");
        await Assert.That(likes.Items[2].VideoId).IsEqualTo("7484637255500319769");
        await Assert.That(likes.Items[2].Episode).IsEqualTo(5);
        await Assert.That(likes.Items[2].LikedAtUnixMilliseconds).IsEqualTo(1795085785000);
        await Assert
            .That((likes.Items[3].Target.Value as Post)?.Id)
            .IsEqualTo("7684461338474578456");

        IReadOnlyList<RelatedWorkItem> related = await client.GetDramaRelatedWorksAsync(
            "7710882919933283352"
        );
        await Assert.That(related.Count).IsEqualTo(1);
        await Assert.That((related[0].Value as Drama)?.Status).IsEqualTo(ReleaseStatus.Upcoming);
    }

    [Test]
    public async Task SearchDramasAndComprehensive_SubscribeItemsAndSeasonRelevance_ArePreserved()
    {
        const string tabJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "search_tabs": [
                {
                  "tab_type": "29",
                  "data": [
                    {
                      "subscribe_items": {
                        "item_id_str": "7708627749404953624",
                        "name": "持械入宋：第十二季",
                        "cover": "https://example.com/12.jpg",
                        "sub_info": "预计12月18日上线",
                        "item_desc": "第十二季简介",
                        "schedule_publish_time": 1797523200,
                        "category_schema": "[{\"name\":\"古代\"},{\"name\":\"剧情\"}]",
                        "tag_info": { "text": "预告" }
                      }
                    },
                    {
                      "video_data": [
                        {
                          "series_id": "7638480377572510745",
                          "title": "东北神枪手1946",
                          "series_status": "1"
                        }
                      ]
                    },
                    {
                      "video_data": [
                        {
                          "series_id": "7704532495357725721",
                          "title": "持械入宋：第十一季",
                          "series_status": "1"
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/search/tab/v"))
                {
                    return tabJson;
                }
                if (path.Contains("/incent_resource/suggestion"))
                {
                    return """{"data":[]}""";
                }
                return """{"code":0,"message":"SUCCESS","data":{}}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<Drama> dramas = await client.SearchDramasAsync("持械入宋：第十二季");
        await Assert.That(dramas.Items.Count).IsEqualTo(3);
        await Assert.That(dramas.Items[0].Id).IsEqualTo("7708627749404953624");
        await Assert.That(dramas.Items[0].Status).IsEqualTo(ReleaseStatus.Upcoming);
        await Assert.That(dramas.Items[0].CreatedAtUnixSeconds).IsEqualTo(1797523200);
        await Assert.That(dramas.Items[0].Remark).IsEqualTo("预计12月18日上线");
        await Assert.That(dramas.Items[1].Id).IsEqualTo("7704532495357725721");
        await Assert.That(dramas.Items[2].Id).IsEqualTo("7638480377572510745");

        SearchPage<ComprehensiveSearchItem> comp = await client.SearchComprehensiveAsync(
            "持械入宋：第十二季"
        );
        await Assert.That(comp.Items.Count).IsEqualTo(3);
        await Assert.That((comp.Items[0].Value as Drama)?.Id).IsEqualTo("7708627749404953624");
        await Assert.That((comp.Items[0].Value as Drama)?.Status).IsEqualTo(ReleaseStatus.Upcoming);
    }

    [Test]
    public async Task SearchVideos_VideoAlbumExtendedStatsAndNumericFields_MapCorrectly()
    {
        const string videoSearchJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "search_tabs": [
                {
                  "tab_type": "30",
                  "data": [
                    {
                      "video_data": [
                        {
                          "series_id": "7706480483017690137",
                          "title": "娇女诡爱畸恋",
                          "play_cnt": 934547,
                          "rec_text": "4106万热度",
                          "ai_usage_type": 1,
                          "album_info": {
                            "album_id": 7706480483017690137,
                            "album_id_str": "7706480483017690137",
                            "title": "娇女诡爱畸恋",
                            "intro": "娇女诡爱畸恋",
                            "episode_cnt": 76,
                            "series_status": "0",
                            "followed_cnt": 129697,
                            "hot_score_text": "4106万热度",
                            "create_time": "1794304811",
                            "sub_title_list": ["更新至76集"],
                            "ugc_user_info": {
                              "user_id": "4320455320409872",
                              "base_info": {
                                "user_id": "4320455320409872",
                                "user_name": "大橘AIGC"
                              }
                            },
                            "video_detail_list": [
                              {
                                "series_id_str": "7706480472527752216",
                                "series_play_cnt": 934547,
                                "digg_cnt": 8448
                              }
                            ]
                          }
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                return path.Contains("/search/tab/v")
                    ? videoSearchJson
                    : """{"code":0,"message":"SUCCESS","data":{}}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<VideoSearchItem> videos = await client.SearchVideosAsync("娇女诡爱畸恋");
        await Assert.That(videos.Items.Count).IsEqualTo(1);
        VideoAlbum? album = videos.Items[0].Value as VideoAlbum;
        await Assert.That(album).IsNotNull();
        await Assert.That(album!.Id).IsEqualTo("7706480483017690137");
        await Assert.That(album.PlayCount).IsEqualTo(934547);
        await Assert.That(album.Heat).IsEqualTo(41_060_000);
        await Assert.That(album.LikeCount).IsEqualTo(8448);
        await Assert.That(album.FavoriteCount).IsEqualTo(129697);
        await Assert.That(album.Status).IsEqualTo(ReleaseStatus.Ongoing);
        await Assert.That(album.Remark).IsEqualTo("更新至76集");
        await Assert.That(album.CreatedAtUnixSeconds).IsEqualTo(1794304811);
        await Assert.That(album.IsAiGenerated).IsTrue();
        await Assert.That(album.Author.Name).IsEqualTo("大橘AIGC");
    }

    [Test]
    public async Task TestGetDramaTrailersAsync_ExtractsTrailerIdsAndMapsShortVideos()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        const string searchJson = """
            {
              "code": 0,
              "message": "success",
              "search_tabs": [
                {
                  "tab_type": 29,
                  "data": [
                    {
                      "subscribe_items": [
                        {
                          "item_id_str": "7600000000000000001",
                          "name": "屠龙：策2",
                          "cover": "https://example.com/drama.jpg",
                          "schema": "sslocal://playlet_reserve?book_id=7600000000000000101%2C7600000000000000102"
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        const string multiVideoJson = """
            {
              "code": 0,
              "message": "success",
              "data": {
                "7600000000000000101": {
                  "video_data": {
                    "series_id": "7600000000000000101",
                    "series_title": "屠龙预告1",
                    "series_intro": "预告简介1",
                    "series_cover": "https://example.com/t1.jpg",
                    "digg_cnt": 120,
                    "followed_cnt": 30,
                    "series_play_cnt": 5000,
                    "ai_usage_type": 1,
                    "duration": 18,
                    "video_id": "v_trailer_1",
                    "video_model": "{\"video_list\":[{\"main_url\":\"https://cdn.example.com/t1.mp4\",\"video_meta\":{\"definition\":\"720p\",\"vwidth\":720,\"vheight\":1280}}]}"
                  }
                },
                "7600000000000000102": {
                  "video_data": {
                    "series_id": "7600000000000000102",
                    "series_title": "屠龙预告2",
                    "series_cover": "https://example.com/t2.jpg",
                    "duration": 25,
                    "video_id": "v_trailer_2"
                  }
                }
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }
                if (path.Contains("/search/tab/v"))
                {
                    return searchJson;
                }
                if (path.Contains("/multi_video_detail/player/v1"))
                {
                    return multiVideoJson;
                }
                return """{"code":0,"message":"success","data":{}}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<Drama> search = await client.SearchDramasAsync("屠龙：策2");
        await Assert.That(search.Items.Count).IsEqualTo(1);
        Drama drama = search.Items[0];
        await Assert.That(drama.TrailerVideoIds.Count).IsEqualTo(2);
        await Assert.That(drama.TrailerVideoIds[0]).IsEqualTo("7600000000000000101");
        await Assert.That(drama.TrailerVideoIds[1]).IsEqualTo("7600000000000000102");

        IReadOnlyList<ShortVideo> trailers = await client.GetDramaTrailersAsync(drama);
        await Assert.That(trailers.Count).IsEqualTo(2);
        await Assert.That(trailers[0].Id).IsEqualTo("7600000000000000101");
        await Assert.That(trailers[0].Title).IsEqualTo("屠龙预告1");
        await Assert.That(trailers[0].LikeCount).IsEqualTo(120);
        await Assert.That(trailers[0].FavoriteCount).IsEqualTo(30);
        await Assert.That(trailers[0].PlayCount).IsEqualTo(5000);
        await Assert.That(trailers[0].IsAiGenerated).IsTrue();
        await Assert.That(trailers[0].Duration).IsEqualTo(TimeSpan.FromSeconds(18));
        await Assert.That(trailers[0].Id).IsEqualTo("7600000000000000101");
        await Assert.That(trailers[1].Id).IsEqualTo("7600000000000000102");
    }

    [Test]
    public async Task TestCreateShareLinkAsync_TwoStepFlowForDramaShortVideoAndPost()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        List<string> multiShareBodies = [];
        List<string> shortUrlQueries = [];

        using MockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }
                if (path.Contains("/reading/user/multi_share_info/v"))
                {
                    multiShareBodies.Add(body ?? string.Empty);
                    if (body?.Contains("7484566994277125145_7484637255605160985") == true)
                    {
                        return """{"code":0,"data":{"7484566994277125145_7484637255605160985":{"share_url":"https://novelquickapp.com/hongguo/ug/pages/video-list-share-ssr?video_series_id=7484566994277125145&vid=7484637255605160985"}}}""";
                    }
                    if (body?.Contains("7660085847240231998") == true)
                    {
                        return """{"code":0,"data":{"7660085847240231998":{"share_url":"https://novelquickapp.com/hongguo/ug/pages/video-pugc-share?video_id=7660085847240231998&share_type=3"}}}""";
                    }
                    if (body?.Contains("7712163266184757785") == true)
                    {
                        return """{"code":0,"data":{"7712163266184757785":{"share_url":"https://novelquickapp.com/hongguo/ug/pages/video-community-share?zlink=https%3A%2F%2Fapplink.novelquickapp.com%2FdVu4P%3FschemeParams%3D%257B%2522post_id%2522%253A%25227712163266184757785%2522%257D&share_type=5"}}}""";
                    }
                }
                if (path.Contains("/reading/user/share/short_url/"))
                {
                    string query = req.RequestUri?.Query ?? string.Empty;
                    shortUrlQueries.Add(query);
                    if (query.Contains("video-list-share-ssr"))
                    {
                        return """{"code":0,"data":"https://novelquickapp.com/s/1C4h5IdtFws/","message":"success"}""";
                    }
                    if (query.Contains("video-pugc-share"))
                    {
                        return """{"code":0,"data":"https://novelquickapp.com/s/9ofLD8YhfKM/","message":"success"}""";
                    }
                    if (query.Contains("video-community-share"))
                    {
                        return """{"code":0,"data":"https://novelquickapp.com/s/JHPdc7FlqCw/","message":"success"}""";
                    }
                }
                return """{"code":0,"message":"success","data":{}}""";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        ShareLink dramaShare = await client.CreateShareLinkAsync(
            ShareTarget.FromDrama("7484566994277125145", "7484637255605160985", title: "请君入我怀")
        );
        await Assert.That(dramaShare.Title).IsEqualTo("请君入我怀");
        await Assert
            .That(dramaShare.ShortUrl)
            .IsEqualTo("https://novelquickapp.com/s/1C4h5IdtFws/");
        await Assert.That(multiShareBodies[0].Contains("video_player_share_button")).IsTrue();

        ShareLink shortShare = await client.CreateShareLinkAsync(
            ShareTarget.FromShortVideo("7660085847240231998")
        );
        await Assert
            .That(shortShare.ShortUrl)
            .IsEqualTo("https://novelquickapp.com/s/9ofLD8YhfKM/");

        ShareLink postShare = await client.CreateShareLinkAsync(
            ShareTarget.FromPost("7712163266184757785", title: "极限拉扯太上头")
        );
        await Assert.That(postShare.Title).IsEqualTo("极限拉扯太上头");
        await Assert.That(postShare.ShortUrl).IsEqualTo("https://novelquickapp.com/s/JHPdc7FlqCw/");
        await Assert.That(multiShareBodies[2].Contains("post_share_button")).IsTrue();

        ShareLinkTarget? resolvedDrama = await client.ResolveShareLinkAsync(dramaShare.Url);
        await Assert.That(resolvedDrama?.Value is DramaShareTarget).IsTrue();
        DramaShareTarget dramaTarget = (DramaShareTarget)resolvedDrama!.Value.Value!;
        await Assert.That(dramaTarget.DramaId).IsEqualTo("7484566994277125145");
        await Assert.That(dramaTarget.VideoId).IsEqualTo("7484637255605160985");

        ShareLinkTarget? resolvedShort = await client.ResolveShareLinkAsync(shortShare.Url);
        await Assert.That(resolvedShort?.Value is ShortVideoShareTarget).IsTrue();
        await Assert
            .That(((ShortVideoShareTarget)resolvedShort!.Value.Value!).VideoId)
            .IsEqualTo("7660085847240231998");

        ShareLinkTarget? resolvedPost = await client.ResolveShareLinkAsync(postShare.Url);
        await Assert.That(resolvedPost?.Value is PostShareTarget).IsTrue();
        await Assert
            .That(((PostShareTarget)resolvedPost!.Value.Value!).PostId)
            .IsEqualTo("7712163266184757785");

        ShareLinkTarget? unresolvedPlain = await client.ResolveShareLinkAsync(
            "https://example.com/drama"
        );
        await Assert.That(unresolvedPlain).IsNull();
    }

    [Test]
    public async Task TestResolveShareLinkAsync_FollowsShortUrlRedirect()
    {
        using RedirectMockHandler handler = new(
            "https://novelquickapp.com/hongguo/ug/pages/video-pugc-share?video_id=7660085847240231998&share_type=3"
        );
        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        ShareLinkTarget? resolved = await client.ResolveShareLinkAsync(
            "https://novelquickapp.com/s/9ofLD8YhfKM/"
        );
        await Assert.That(resolved?.Value is ShortVideoShareTarget).IsTrue();
        await Assert
            .That(((ShortVideoShareTarget)resolved!.Value.Value!).VideoId)
            .IsEqualTo("7660085847240231998");
    }

    [Test]
    public async Task TestGetDailyReleasesAsync_SupportsTypeFilterAndTrailerIds()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        const string dailyJson = """
            {
              "code": 0,
              "message": "success",
              "data": {
                "subscribe_items": [
                  {
                    "is_online": false,
                    "item_id": "7700000000000000801",
                    "name": "日历新剧",
                    "item_desc": "简介",
                    "cover": "https://example.com/daily.jpg",
                    "schema": "dragon8662://videoDetail?book_id=7712707985184656408,7716125215045979161&feed_type=trailer"
                  }
                ],
                "has_more": false,
                "next_offset": 24,
                "session_id": "daily-sess-1"
              }
            }
            """;

        List<string> queries = [];
        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }
                if (path.Contains("/subscribe/list/"))
                {
                    queries.Add(Uri.UnescapeDataString(req.RequestUri?.Query ?? string.Empty));
                }
                return dailyJson;
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetDailyReleasesAsync(type: DramaType.AiDrama)
        );

        DailyReleasePage page = await client.GetDailyReleasesAsync(type: DramaType.LiveDrama);
        await Assert.That(page.Items.Count).IsEqualTo(1);
        await Assert.That(page.Items[0].Drama.TrailerVideoIds.Count).IsEqualTo(2);
        await Assert.That(page.Items[0].Drama.TrailerVideoIds[0]).IsEqualTo("7712707985184656408");
        await Assert
            .That(queries[0].Contains("\"genre\":[\"shortplay\"]", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task TestGetUpcomingReservationsAsync_SupportsThreeLevelFilters()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        const string reservationJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "subscribe_items": [
                  {
                    "item_id": "7700000000000000901",
                    "name": "末世大佬穿成豪门后妈",
                    "schema": "dragon8662://videoDetail?book_id=7709812986474417177,7710132445223324697&feed_type=trailer"
                  }
                ],
                "has_more": true,
                "next_offset": 10
              }
            }
            """;

        List<string> queries = [];
        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }
                if (path.Contains("/subscribe/list/"))
                {
                    queries.Add(Uri.UnescapeDataString(req.RequestUri?.Query ?? string.Empty));
                }
                return reservationJson;
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetUpcomingReservationsAsync(type: DramaType.AiDrama)
        );

        ReservationPage defaultPage = await client.GetUpcomingReservationsAsync();
        await Assert.That(defaultPage.Items.Count).IsEqualTo(1);
        await Assert.That(queries[0].Contains("select_items=", StringComparison.Ordinal)).IsFalse();

        ReservationPage filteredPage = await client.GetUpcomingReservationsAsync(
            offset: 0,
            count: 10,
            type: DramaType.MotionComic,
            audience: AudienceChannel.Female,
            sort: ReservationSortOrder.FastestOnline
        );
        await Assert.That(filteredPage.Items.Count).IsEqualTo(1);
        await Assert
            .That(
                queries[1]
                    .Contains(
                        "\"genre\":[\"comic_series\"],\"gender\":[\"female\"],\"sort\":[\"fastest_online\"]",
                        StringComparison.Ordinal
                    )
            )
            .IsTrue();
    }

    [Test]
    public async Task TestSearchVideos_GetShortVideoDetails_AndBookDetails()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        const string searchVideoJson = """
            {
              "code": 0,
              "search_tabs": [
                {
                  "tab_type": 30,
                  "data": [
                    {
                      "video_data": [
                        {
                          "series_id": "7694201062277794840",
                          "vid": "7694201062277794840",
                          "title": "预告短视频",
                          "cover": "https://example.com/sv.jpg",
                          "duration": 30,
                          "content_type": 1001,
                          "digged_count": 1489,
                          "play_cnt": 621980,
                          "video_detail": {
                            "series_id": "7694201062277794840",
                            "followed_cnt": 88,
                            "ai_usage_type": 1,
                            "ugc_user_info": {
                              "user_id": "3287981413901433",
                              "base_info": {
                                "user_id": "3287981413901433",
                                "user_name": "云梦动漫",
                                "user_avatar": "https://example.com/u.jpg"
                              }
                            }
                          }
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        const string shortVideoDetailJson = """
            {
              "code": 0,
              "data": {
                "video_data": {
                  "series_id": "7694201062277794840",
                  "series_title": "预告短视频",
                  "series_cover": "https://example.com/sv.jpg",
                  "duration": 30,
                  "ai_usage_type": 1
                }
              }
            }
            """;

        const string directoryJson = """
            {
              "code": 0,
              "data": {
                "book_info": {
                  "book_id": "7414011485757639704",
                  "book_name": "关于南朝贵公子是我冒充的这回事",
                  "book_short_name": "南朝贵公子",
                  "author": "东周公子南",
                  "author_info": {
                    "user_id": "92788781251552",
                    "user_name": "东周公子南",
                    "user_avatar": "https://example.com/author.jpg",
                    "description": "历史作者"
                  },
                  "abstract": "简介",
                  "category": "历史古代",
                  "score": "9.7",
                  "word_number": "1606313",
                  "read_count": "425328",
                  "serial_count": "521",
                  "creation_status": "1",
                  "thumb_url": "https://example.com/novel.jpg",
                  "tags": "历史古代,魂穿"
                },
                "item_data_list": [
                  {
                    "item_id": "1001",
                    "title": "第一章",
                    "volume_name": "第一卷",
                    "chapter_word_number": 3200,
                    "first_pass_time": 1700000000
                  }
                ]
              }
            }
            """;

        const string comicDetailJson = """
            {
              "code": 0,
              "data": {
                "comic_data": {
                  "book_id": "7125633571594701838",
                  "book_name": "叛逆小厨娘",
                  "author": "咪咕动漫",
                  "score": "8.9",
                  "read_count": "3177",
                  "serial_count": "98",
                  "creation_status": "0",
                  "category": "古风",
                  "tags": "古风,复仇"
                }
              }
            }
            """;

        const string audioDetailJson = """
            {
              "code": 0,
              "data": {
                "book_id": "7545734017371343934",
                "book_name": "有声测试",
                "author": "主播甲",
                "category": "悬疑",
                "score": "9.1",
                "listen_count": 50000,
                "word_number": 800000,
                "duration": 36000,
                "serial_count": 2038,
                "related_novel_bookid": "7414011485757639704",
                "audio_thumb_url_hd": "https://example.com/audio_hd.jpg"
              }
            }
            """;

        const string multiDetailJson = """
            {
              "code": 0,
              "data": [
                {
                  "book_id": "7414011485757639704",
                  "book_name": "关于南朝贵公子是我冒充的这回事",
                  "author": "东周公子南",
                  "score": "9.7",
                  "word_number": "1606313",
                  "serial_count": "521",
                  "category": "历史古代",
                  "thumb_url": "https://example.com/novel.jpg"
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }

                if (path.Contains("/search/tab/v"))
                {
                    return searchVideoJson;
                }

                if (path.Contains("/novel/player/video_detail/v1"))
                {
                    return shortVideoDetailJson;
                }

                if (path.Contains("/directory/all_items/v"))
                {
                    string q = req.RequestUri?.Query ?? string.Empty;
                    if (q.Contains("7125633571594701838"))
                    {
                        return """{"code":0,"data":{"book_info":{"book_id":"7125633571594701838","book_name":"叛逆小厨娘","author":"咪咕动漫"},"item_data_list":[{"item_id":"2001","title":"第1话"}]}}""";
                    }
                    if (q.Contains("7545734017371343934"))
                    {
                        return """{"code":0,"data":{"book_info":{"book_id":"7545734017371343934","book_name":"有声测试","author":"主播甲"},"item_data_list":[{"item_id":"3001","title":"第1集"}]}}""";
                    }
                    return directoryJson;
                }
                if (path.Contains("/comic_tab/comic_detail/v"))
                {
                    return comicDetailJson;
                }

                if (path.Contains("/audio/detail/"))
                {
                    return audioDetailJson;
                }

                if (path.Contains("/bookapi/multi-detail/v"))
                {
                    return multiDetailJson;
                }

                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<VideoSearchItem> videos = await client.SearchVideosAsync("请君");
        ShortVideo? sv = videos.Items[0].Value as ShortVideo;
        await Assert.That(sv).IsNotNull();
        await Assert.That(sv!.LikeCount).IsEqualTo(1489);
        await Assert.That(sv.FavoriteCount).IsEqualTo(88);
        await Assert.That(sv.PlayCount).IsEqualTo(621980);
        await Assert.That(sv.Author.Id).IsEqualTo("3287981413901433");
        await Assert.That(sv.Author.Name).IsEqualTo("云梦动漫");
        await Assert.That(sv.IsAiGenerated).IsTrue();

        ShortVideo svDetail = await client.GetShortVideoDetailsAsync("7694201062277794840");
        await Assert.That(svDetail.IsAiGenerated).IsTrue();

        NovelDetails novelDetails = await client.GetNovelDetailsAsync("7414011485757639704");
        await Assert.That(novelDetails.Novel.Author.Id).IsEqualTo("92788781251552");
        await Assert.That(novelDetails.Novel.Author.Name).IsEqualTo("东周公子南");
        await Assert.That(novelDetails.Novel.Score).IsEqualTo(9.7);
        await Assert.That(novelDetails.Novel.WordCount).IsEqualTo(1606313);
        await Assert.That(novelDetails.Novel.Category).IsEqualTo("历史古代");
        await Assert.That(novelDetails.Chapters.Count).IsEqualTo(1);
        await Assert.That(novelDetails.Chapters[0].WordCount).IsEqualTo(3200);

        ComicDetails comicDetails = await client.GetComicDetailsAsync("7125633571594701838");
        await Assert.That(comicDetails.Comic.Author.Name).IsEqualTo("咪咕动漫");
        await Assert.That(comicDetails.Comic.Score).IsEqualTo(8.9);
        await Assert.That(comicDetails.Comic.Category).IsEqualTo("古风");
        await Assert.That(comicDetails.Chapters.Count).IsEqualTo(1);

        AudiobookDetails audioDetails = await client.GetAudiobookDetailsAsync(
            "7545734017371343934"
        );
        await Assert.That(audioDetails.Audiobook.Author.Name).IsEqualTo("主播甲");
        await Assert.That(audioDetails.Audiobook.Duration).IsEqualTo(TimeSpan.FromSeconds(36000));
        await Assert.That(audioDetails.Audiobook.SourceNovelId).IsEqualTo("7414011485757639704");
        await Assert.That(audioDetails.Chapters.Count).IsEqualTo(1);

        IReadOnlyList<Novel> batchNovels = await client.GetBatchNovelDetailsAsync([
            "7414011485757639704",
        ]);
        await Assert.That(batchNovels.Count).IsEqualTo(1);
        await Assert.That(batchNovels[0].Author.Name).IsEqualTo("东周公子南");
    }

    [Test]
    public async Task TestSupplementedFieldMappingsAsync()
    {
        const string multiDetailJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "7655989434612993086": {
                  "video_data": {
                    "series_id": "7655989434612993086",
                    "series_title": "测试短剧",
                    "series_intro": "简介",
                    "series_cover": "https://example.com/drama.jpg",
                    "category_schema": "古装",
                    "episode_cnt": 108,
                    "series_play_cnt": 2003047,
                    "ai_usage_type": 1
                  }
                }
              }
            }
            """;

        const string albumDetailJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "album_data": {
                  "album_id_str": "7684155831792700441",
                  "title": "测试合集",
                  "intro": "合集简介",
                  "cover": "https://example.com/album.jpg",
                  "episode_cnt": 74,
                  "play_cnt": 12345,
                  "followed_cnt": 62492,
                  "series_status": 1,
                  "create_time": 1794304808,
                  "ugc_user_info": {
                    "user_id": "3629935939560651",
                    "base_info": {
                      "user_id": "3629935939560651",
                      "user_name": "邻家讲故事",
                      "user_avatar": "https://example.com/avatar.jpg"
                    }
                  },
                  "video_detail_list": []
                }
              }
            }
            """;

        const string likeListJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "count": 2,
                "has_more": false,
                "next_offset": 2,
                "mixed_data_list": [
                  {
                    "data_type": 1,
                    "video_category_type": "pugc_album_video",
                    "video_detail_info": {
                      "video_detail_info": {
                        "series_id_str": "7706480472527752216",
                        "related_album_id": 7706480483017690137,
                        "series_title": "点赞合集",
                        "series_cover": "https://example.com/liked-album.jpg",
                        "episode_cnt": 10,
                        "digg_cnt": 10249
                      }
                    }
                  },
                  {
                    "data_type": 2,
                    "video_data": {
                      "vid": "7655989434612993999",
                      "series_id": "7655989434612993086",
                      "episode": 1,
                      "video_detail": {
                        "series_id": "7655989434612993086",
                        "series_title": "点赞短剧",
                        "series_cover": "https://example.com/liked-drama.jpg",
                        "episode_cnt": 108,
                        "series_status": "1",
                        "series_play_cnt": 2003047
                      }
                    }
                  }
                ]
              }
            }
            """;

        const string subscribeListJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "has_more": false,
                "next_offset": 1,
                "subscribe_items": [
                  {
                    "item_id": "7625163433746385944",
                    "name": "一品布衣5:入蜀篇",
                    "cover": "https://example.com/res.jpg",
                    "is_online": false,
                    "category": "历史古代",
                    "categories": ["历史古代", "古风权谋"]
                  },
                  {
                    "item_id": "7702034269878635545",
                    "is_online": true,
                    "category": "古装",
                    "categories": ["古装", "朝堂谋略"],
                    "subscribe_data": {
                      "series_id": "7709157028916120638",
                      "vid": "7709157036298079294",
                      "title": "谁说纨绔不能当状元！第七季",
                      "cover": "https://example.com/online-res.jpg"
                    }
                  }
                ]
              }
            }
            """;

        const string userProfileJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "common_list_info": { "cursor": "", "has_more": false },
                "data_list": [
                  {
                    "data_type": 1,
                    "album": {
                      "album_id": "7706480483017690137",
                      "album_name": "娇女诡爱畸恋",
                      "desc": "合集描述",
                      "thumb_url": "https://example.com/user-album.jpg",
                      "video_count": 12,
                      "publish_time": 1794304808,
                      "series_status": 1,
                      "consumer_info": {
                        "play_num": "36301369",
                        "hot_score": "4244万热度",
                        "digg_count": "88",
                        "followed_cnt": "99"
                      }
                    }
                  }
                ]
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/novel/player/multi_video_detail/player/v1"))
                {
                    return multiDetailJson;
                }
                if (path.Contains("/novel/player/album_detail/v1"))
                {
                    return albumDetailJson;
                }
                if (path.Contains("/reading/ugc/action/mget/v"))
                {
                    return likeListJson;
                }
                if (path.Contains("/reading/user/subscribe/list/"))
                {
                    return subscribeListJson;
                }
                if (path.Contains("/novel/commentapi/user/profile/"))
                {
                    return userProfileJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        IReadOnlyList<DramaDetails> dramas = await client.GetBatchDramaDetailsAsync([
            "7655989434612993086",
        ]);
        await Assert.That(dramas.Count).IsEqualTo(1);
        await Assert.That(dramas[0].Drama.PlayCount).IsEqualTo(2003047);
        await Assert.That(dramas[0].Drama.IsAiGenerated).IsTrue();

        VideoAlbumDetails albumDetails = await client.GetVideoAlbumDetailsAsync(
            "7684155831792700441"
        );
        await Assert.That(albumDetails.Album.Author.Id).IsEqualTo("3629935939560651");
        await Assert.That(albumDetails.Album.Author.Name).IsEqualTo("邻家讲故事");

        LikePage likes = await client.GetLikesAsync();
        await Assert.That(likes.Items.Count).IsEqualTo(2);
        VideoAlbum? likedAlbum = likes.Items[0].Target.Value as VideoAlbum;
        Drama? likedDrama = likes.Items[1].Target.Value as Drama;
        await Assert.That(likedAlbum).IsNotNull();
        await Assert.That(likedAlbum!.LikeCount).IsEqualTo(10249);
        await Assert.That(likedDrama).IsNotNull();
        await Assert.That(likedDrama!.PlayCount).IsEqualTo(2003047);

        ReservationPage reservations = await client.GetUpcomingReservationsAsync();
        await Assert.That(reservations.Items.Count).IsEqualTo(2);
        await Assert.That(reservations.Items[0].Category).IsEqualTo("历史古代");
        await Assert.That(reservations.Items[0].Tags.Count).IsEqualTo(2);
        await Assert.That(reservations.Items[0].Tags[0]).IsEqualTo("历史古代");
        await Assert.That(reservations.Items[0].Tags[1]).IsEqualTo("古风权谋");
        await Assert.That(reservations.Items[1].Id).IsEqualTo("7702034269878635545");
        await Assert.That(reservations.Items[1].DramaId).IsEqualTo("7709157028916120638");
        await Assert.That(reservations.Items[1].VideoId).IsEqualTo("7709157036298079294");
        await Assert.That(reservations.Items[1].Title).IsEqualTo("谁说纨绔不能当状元！第七季");
        await Assert
            .That(reservations.Items[1].CoverUrl)
            .IsEqualTo("https://example.com/online-res.jpg");

        UserWorkPage works = await client.GetUserWorksAsync(
            "4320455320409872",
            new UserWorksQuery { Count = 20 }
        );
        await Assert.That(works.Items.Count).IsEqualTo(1);
        VideoAlbum? userAlbum = works.Items[0].Value as VideoAlbum;
        await Assert.That(userAlbum).IsNotNull();
        await Assert.That(userAlbum!.PlayCount).IsEqualTo(36301369);
        await Assert.That(userAlbum.Heat).IsEqualTo(42440000);
        await Assert.That(userAlbum.LikeCount).IsEqualTo(88);
        await Assert.That(userAlbum.FavoriteCount).IsEqualTo(99);
        await Assert.That(userAlbum.Status).IsEqualTo(ReleaseStatus.Completed);
        await Assert.That(userAlbum.CreatedAtUnixSeconds).IsEqualTo(1794304808);
    }

    [Test]
    public async Task TestGetFollowersAndFollowingsAsync()
    {
        using HttpClient anonHttp = new(new MockHandler((_, _) => "{}"));
        using PhoenixReadApiClient anonClient = new(anonHttp);
        await Assert
            .That(async () => await anonClient.GetFollowersAsync())
            .Throws<PhoenixReadApiAuthenticationException>();
        await Assert
            .That(async () => await anonClient.GetFollowingsAsync())
            .Throws<PhoenixReadApiAuthenticationException>();

        int? lastCommentSource = null;
        string lastPath = string.Empty;
        using AuthFollowMockHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                lastPath = path;
                if (path.Contains("/passport/mobile/send_code/v1"))
                {
                    return ("""{"message":"success","data":{"retry_time":60}}""", null);
                }
                if (path.Contains("/passport/mobile/sms_login/"))
                {
                    return (
                        """{"message":"success","data":{"user_id":"2996637849889472","user_id_str":"2996637849889472","session_key":"sess_1"}}""",
                        "tok_1"
                    );
                }
                if (path.Contains("/reading/user/info/v1/"))
                {
                    return (
                        """{"code":0,"message":"success","data":{"req_id":2996637849889472,"user_id":"#c1967_encoded","biz_user_id":"219644527709","user_name":"当前用户"}}""",
                        null
                    );
                }
                if (path.Contains("/novel/commentapi/relation/list/2996637849889472/v1"))
                {
                    if (body?.Contains("1508", StringComparison.Ordinal) == true)
                    {
                        lastCommentSource = 1508;
                        return (
                            """{"code":0,"message":"请求成功","data":{"common_list_info":{"cursor":"0","has_more":false},"is_privacy_on":true,"ugc_user_list":[]}}""",
                            null
                        );
                    }
                    if (body?.Contains("1507", StringComparison.Ordinal) == true)
                    {
                        lastCommentSource = 1507;
                        return (
                            """{"code":0,"message":"请求成功","data":{"common_list_info":{"cursor":"20","has_more":true},"is_privacy_on":false,"ugc_user_list":[{"user_id":"2830573464456548","base_info":{"user_id":"2830573464456548","user_name":"雕狸.狮狒","user_avatar":"https://example.com/a.jpg"},"user_relation":{"can_follow":true,"relation_type":2},"user_tag":{"is_author":false}}]}}""",
                            null
                        );
                    }
                }
                return ("{}", null);
            }
        );

        using HttpClient authHttp = new(handler);
        using PhoenixReadApiClient authClient = new(authHttp);
        await authClient.SendVerificationCodeAsync("13800138000");
        await authClient.LoginAsync("13800138000", "123456");

        AuthenticatedUser currentUser = await authClient.GetCurrentUserInfoAsync();
        await Assert.That(currentUser.Id).IsEqualTo("2996637849889472");

        UserRelationPage followers = await authClient.GetFollowersAsync();
        await Assert.That(lastPath).Contains("/novel/commentapi/relation/list/2996637849889472/v1");
        await Assert.That(lastCommentSource).IsEqualTo(1508);
        await Assert.That(followers.IsPrivacyProtected).IsTrue();
        await Assert.That(followers.Items.Count).IsEqualTo(0);

        UserRelationPage followings = await authClient.GetFollowingsAsync();
        await Assert.That(lastPath).Contains("/novel/commentapi/relation/list/2996637849889472/v1");
        await Assert.That(lastCommentSource).IsEqualTo(1507);
        await Assert.That(followings.IsPrivacyProtected).IsFalse();
        await Assert.That(followings.HasMore).IsTrue();
        await Assert.That(followings.Cursor).IsEqualTo("20");
        await Assert.That(followings.Items.Count).IsEqualTo(1);
        await Assert.That(followings.Items[0].User.Id).IsEqualTo("2830573464456548");
        await Assert.That(followings.Items[0].User.Name).IsEqualTo("雕狸.狮狒");
        await Assert.That(followings.Items[0].IsFollowing).IsTrue();
    }

    [Test]
    public async Task TestGetBatchShortVideoDetailsAsync()
    {
        const string multiVideoDetailJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "7687184554406202430": {
                  "video_data": {
                    "series_id_str": "7687184554406202430",
                    "series_title": "批量短视频1",
                    "series_intro": "简介1",
                    "series_cover": "https://example.com/v1.jpg",
                    "duration": 120,
                    "digg_cnt": 500,
                    "followed_cnt": 80,
                    "has_digg": true,
                    "followed": false,
                    "series_play_cnt": "123456",
                    "ai_usage_type": 1,
                    "ugc_user_info": {
                      "user_id": "10001",
                      "base_info": {
                        "user_id": "10001",
                        "user_name": "创作者甲"
                      }
                    },
                    "video_list": [
                      { "vid": "7687184554406202430" }
                    ]
                  }
                },
                "7688134549586316313": {
                  "video_data": {
                    "series_id_str": "7688134549586316313",
                    "series_title": "批量短视频2",
                    "series_cover": "https://example.com/v2.jpg",
                    "duration": 65,
                    "digg_cnt": 42
                  }
                }
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/novel/player/multi_video_detail/player/v1"))
                {
                    return multiVideoDetailJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert
            .That(async () => await client.GetBatchShortVideoDetailsAsync(null!))
            .Throws<ArgumentNullException>();
        await Assert
            .That(async () => await client.GetBatchShortVideoDetailsAsync(["abc"]))
            .Throws<ArgumentException>();

        IReadOnlyList<ShortVideo> empty = await client.GetBatchShortVideoDetailsAsync([]);
        await Assert.That(empty.Count).IsEqualTo(0);

        IReadOnlyList<ShortVideo> items = await client.GetBatchShortVideoDetailsAsync([
            "7687184554406202430",
            "7687184554406202430",
            "7688134549586316313",
        ]);
        await Assert.That(items.Count).IsEqualTo(2);
        await Assert.That(items[0].Id).IsEqualTo("7687184554406202430");
        await Assert.That(items[0].Title).IsEqualTo("批量短视频1");
        await Assert.That(items[0].Author.Name).IsEqualTo("创作者甲");
        await Assert.That(items[0].LikeCount).IsEqualTo(500);
        await Assert.That(items[0].FavoriteCount).IsEqualTo(80);
        await Assert.That(items[0].IsLiked).IsTrue();
        await Assert.That(items[0].IsFavorited).IsFalse();
        await Assert.That(items[0].PlayCount).IsEqualTo(123456);
        await Assert.That(items[0].IsAiGenerated).IsTrue();
        await Assert.That(items[1].Id).IsEqualTo("7688134549586316313");
        await Assert.That(items[1].LikeCount).IsEqualTo(42);
    }

    [Test]
    public async Task TestGetBatchVideoAlbumDetailsAsync()
    {
        const string multiVideoDetailJson = """
            {
              "code": 0,
              "message": "SUCCESS",
              "data": {
                "7638877994391456793": {
                  "video_data": {
                    "series_id_str": "7638877994391456793",
                    "series_title": "萌宝渺渺救反派 ",
                    "series_intro": "反派们，我云渺渺来拯救你们啦！",
                    "series_cover": "https://example.com/album1.jpg",
                    "followed_cnt": 68515,
                    "hot_score": 12174651,
                    "series_status": 1,
                    "create_time": 1778564880,
                    "ai_usage_type": 3
                  }
                },
                "7708763803575405630": {
                  "video_data": {
                    "series_id_str": "7708763803575405630",
                    "series_title": "历史科普故事",
                    "series_cover": "https://example.com/album2.jpg",
                    "followed_cnt": 30737,
                    "hot_score": 39955588,
                    "series_status": 0,
                    "create_time": 1794836438,
                    "ai_usage_type": 0
                  }
                }
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/novel/player/multi_video_detail/player/v1"))
                {
                    return multiVideoDetailJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert
            .That(async () => await client.GetBatchVideoAlbumDetailsAsync(null!))
            .Throws<ArgumentNullException>();
        await Assert
            .That(async () => await client.GetBatchVideoAlbumDetailsAsync(["invalid"]))
            .Throws<ArgumentException>();

        IReadOnlyList<VideoAlbum> empty = await client.GetBatchVideoAlbumDetailsAsync([]);
        await Assert.That(empty.Count).IsEqualTo(0);

        IReadOnlyList<VideoAlbum> albums = await client.GetBatchVideoAlbumDetailsAsync([
            "7638877994391456793",
            "7638877994391456793",
            "7708763803575405630",
        ]);
        await Assert.That(albums.Count).IsEqualTo(2);
        await Assert.That(albums[0].Id).IsEqualTo("7638877994391456793");
        await Assert.That(albums[0].Title).IsEqualTo("萌宝渺渺救反派");
        await Assert.That(albums[0].FavoriteCount).IsEqualTo(68515);
        await Assert.That(albums[0].Heat).IsEqualTo(12174651);
        await Assert.That(albums[0].Status).IsEqualTo(ReleaseStatus.Completed);
        await Assert.That(albums[0].CreatedAtUnixSeconds).IsEqualTo(1778564880);
        await Assert.That(albums[0].IsAiGenerated).IsTrue();
        await Assert.That(albums[1].Id).IsEqualTo("7708763803575405630");
        await Assert.That(albums[1].Status).IsEqualTo(ReleaseStatus.Ongoing);
        await Assert.That(albums[1].IsAiGenerated).IsFalse();
    }

    [Test]
    public async Task TestGetBatchPostDetailsAsync()
    {
        const string multiPostJson = """
            {
              "code": 0,
              "message": "success",
              "data": {
                "post_data": [
                  {
                    "post_id": "7528357314795258403",
                    "common": {
                      "title": "帖子1",
                      "content": { "pure_text": "正文1" },
                      "user_info": { "id": "101", "name": "作者1" }
                    },
                    "stat": { "digg_count": 11, "reply_count": 2, "collect_count": 3 }
                  },
                  {
                    "post_id": "7480614199597777445",
                    "common": {
                      "title": "帖子2",
                      "content": { "pure_text": "正文2" },
                      "user_info": { "id": "102", "name": "作者2" }
                    },
                    "stat": { "digg_count": 22 },
                    "expand": {
                      "videos": [
                        {
                          "series_id": "7653099072013749273",
                          "title": "屠龙：策",
                          "episode_cnt": 75,
                          "series_status": 1,
                          "video_content_type": 1
                        },
                        {
                          "series_id": "7656731454444948504",
                          "title": "屠龙：策2",
                          "episode_cnt": 0,
                          "series_status": 1,
                          "video_content_type": 1002,
                          "subscribed": false
                        }
                      ]
                    }
                  }
                ]
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/novel/articleapi/post_data/multi_get/v1/"))
                {
                    return multiPostJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await Assert
            .That(async () => await client.GetBatchPostDetailsAsync(null!))
            .Throws<ArgumentNullException>();
        await Assert
            .That(async () => await client.GetBatchPostDetailsAsync(["abc"]))
            .Throws<ArgumentException>();

        IReadOnlyList<Post> empty = await client.GetBatchPostDetailsAsync([]);
        await Assert.That(empty.Count).IsEqualTo(0);

        IReadOnlyList<Post> posts = await client.GetBatchPostDetailsAsync([
            "7528357314795258403",
            "7528357314795258403",
            "7480614199597777445",
        ]);
        await Assert.That(posts.Count).IsEqualTo(2);
        await Assert.That(posts[0].Id).IsEqualTo("7528357314795258403");
        await Assert.That(posts[0].Title).IsEqualTo("帖子1");
        await Assert.That(posts[0].LikeCount).IsEqualTo(11);
        await Assert.That(posts[1].Id).IsEqualTo("7480614199597777445");
        await Assert.That(posts[1].Title).IsEqualTo("帖子2");
        await Assert.That(posts[1].RelatedDramas.Count).IsEqualTo(2);
        await Assert.That(posts[1].RelatedDramas[0].Status).IsEqualTo(ReleaseStatus.Completed);
        await Assert.That(posts[1].RelatedDramas[1].Status).IsEqualTo(ReleaseStatus.Upcoming);
    }

    [Test]
    public async Task TestSearchFiltersAsync()
    {
        List<string> capturedUrls = [];
        const string emptyTabJson = """{"code":0,"message":"success","search_tabs":[]}""";
        using MockHandler handler = new(
            (req, _) =>
            {
                capturedUrls.Add(req.RequestUri?.Query ?? string.Empty);
                return emptyTabJson;
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        await client.SearchDramasAsync(
            "请君入我心",
            filter: DramaSearchFilter.LiveDrama | DramaSearchFilter.MotionComic
        );
        await client.SearchDramasAsync("请君入我心", filter: DramaSearchFilter.FilmAndTv);
        await client.SearchComprehensiveAsync(
            "请君入我心",
            filter: ComprehensiveSearchFilter.ShortVideo | ComprehensiveSearchFilter.Post
        );
        await client.SearchComprehensiveAsync("请君入我心");

        await Assert
            .That(
                capturedUrls.Any(q =>
                    q.Contains(
                        "selected_items=content_type_short_play%2Ccontent_type_dynamic_comic"
                    )
                )
            )
            .IsTrue();
        await Assert
            .That(capturedUrls.Any(q => q.Contains("selected_items=content_type_long_video")))
            .IsTrue();
        await Assert
            .That(
                capturedUrls.Any(q =>
                    q.Contains("selected_items=content_type_pugc_video%2Ccontent_type_picture_post")
                )
            )
            .IsTrue();
        await Assert.That(capturedUrls[^1].Contains("selected_items=")).IsFalse();

        await Assert
            .That(async () =>
                await client.SearchDramasAsync("test", filter: (DramaSearchFilter)999)
            )
            .Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(async () =>
                await client.SearchComprehensiveAsync(
                    "test",
                    filter: (ComprehensiveSearchFilter)999
                )
            )
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task TestShortVideoRelatedDramaStatusAsync()
    {
        const string videoDetailJson = """
            {
              "code": 0,
              "message": "success",
              "data": {
                "video_data": {
                  "series_id": "7625579642094619673",
                  "series_title": "预告短视频",
                  "duration": 55,
                  "digg_cnt": 100,
                  "followed_cnt": 20,
                  "has_digg": true,
                  "followed": false,
                  "video_detail_list": [
                    {
                      "series_id": "7625163433746385944",
                      "series_title": "一品布衣5:入蜀篇",
                      "episode_cnt": 0,
                      "online_time": 1798646400,
                      "online_subscribed": false,
                      "series_status": 1,
                      "status": 1
                    },
                    {
                      "series_id": "7501903980654513214",
                      "series_title": "君自坐北我望南",
                      "episode_cnt": 60,
                      "series_status": 1,
                      "status": 1
                    }
                  ]
                }
              }
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/novel/player/video_detail/v1/"))
                {
                    return videoDetailJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        ShortVideo video = await client.GetShortVideoDetailsAsync("7625579642094619673");
        await Assert.That(video.FavoriteCount).IsEqualTo(20);
        await Assert.That(video.IsLiked).IsTrue();
        await Assert.That(video.IsFavorited).IsFalse();
        await Assert.That(video.RelatedDramas.Count).IsEqualTo(2);
        await Assert.That(video.RelatedDramas[0].Status).IsEqualTo(ReleaseStatus.Upcoming);
        await Assert.That(video.RelatedDramas[1].Status).IsEqualTo(ReleaseStatus.Completed);
    }

    [Test]
    public async Task TestSearchVideosRelatedDramaStatusAsync()
    {
        const string searchJson = """
            {
              "code": 0,
              "message": "success",
              "search_tabs": [
                {
                  "tab_type": 30,
                  "has_more": false,
                  "search_id": "search-video-rel-1",
                  "data": [
                    {
                      "video_data": [
                        {
                          "series_id": "7600000000000000101",
                          "content_type": 1001,
                          "title": "女相师2预告",
                          "video_detail": {
                            "series_id": "7600000000000000101",
                            "video_detail_list": [
                              {
                                "series_id": "7600680161347898430",
                                "series_title": "女相师2",
                                "status": 0,
                                "online_time": 1798646400,
                                "online_subscribed": false
                              }
                            ]
                          }
                        }
                      ]
                    },
                    {
                      "video_data": [
                        {
                          "series_id": "7600000000000000102",
                          "content_type": 1001,
                          "title": "女相师正片剪辑",
                          "video_detail": {
                            "series_id": "7600000000000000102",
                            "video_detail_list": [
                              {
                                "series_id": "7598093941161856025",
                                "series_title": "女相师",
                                "series_status": 1,
                                "status": 1,
                                "episode_cnt": 60
                              }
                            ]
                          }
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        using MockHandler handler = new(
            (req, _) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("/reading/bookapi/search/tab/v"))
                {
                    return searchJson;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(httpClient);

        SearchPage<VideoSearchItem> page = await client.SearchVideosAsync("女相师");
        await Assert.That(page.Items.Count).IsEqualTo(2);
        ShortVideo? sv0 = page.Items[0].Value as ShortVideo;
        ShortVideo? sv1 = page.Items[1].Value as ShortVideo;
        await Assert.That(sv0).IsNotNull();
        await Assert.That(sv1).IsNotNull();
        await Assert.That(sv0!.RelatedDramas.Count).IsEqualTo(1);
        await Assert.That(sv0.RelatedDramas[0].Status).IsEqualTo(ReleaseStatus.Upcoming);
        await Assert.That(sv1!.RelatedDramas.Count).IsEqualTo(1);
        await Assert.That(sv1.RelatedDramas[0].Status).IsEqualTo(ReleaseStatus.Completed);
    }

    private sealed class AuthFollowMockHandler(
        Func<HttpRequestMessage, string?, (string Json, string? Token)> responder
    ) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            string? body = null;
            if (request.Content is not null)
            {
                if (request.Content.Headers.ContentEncoding.Contains("gzip"))
                {
                    byte[] compressed = await request
                        .Content.ReadAsByteArrayAsync(cancellationToken)
                        .ConfigureAwait(false);
                    using MemoryStream input = new(compressed);
                    using System.IO.Compression.GZipStream gzip = new(
                        input,
                        System.IO.Compression.CompressionMode.Decompress
                    );
                    using StreamReader reader = new(gzip, Encoding.UTF8);
                    body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    body = await request
                        .Content.ReadAsStringAsync(cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            (string json, string? token) = responder(request, body);
            HttpResponseMessage response = new(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
            if (!string.IsNullOrEmpty(token))
            {
                response.Headers.TryAddWithoutValidation("x-tt-token", token);
                response.Headers.TryAddWithoutValidation("Set-Cookie", "sessionid=sess_1; Path=/");
            }
            return response;
        }
    }

    private sealed class RedirectMockHandler(string redirectLocation) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            HttpResponseMessage response = new(HttpStatusCode.Found);
            response.Headers.Location = new Uri(redirectLocation);
            return Task.FromResult(response);
        }
    }

    private sealed class MockHandler(Func<HttpRequestMessage, string?, string> responder)
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            string? body = null;
            if (request.Content is not null)
            {
                if (request.Content.Headers.ContentEncoding.Contains("gzip"))
                {
                    byte[] compressed = await request
                        .Content.ReadAsByteArrayAsync(cancellationToken)
                        .ConfigureAwait(false);
                    using MemoryStream input = new(compressed);
                    using System.IO.Compression.GZipStream gzip = new(
                        input,
                        System.IO.Compression.CompressionMode.Decompress
                    );
                    using StreamReader reader = new(gzip, System.Text.Encoding.UTF8);
                    body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    body = await request
                        .Content.ReadAsStringAsync(cancellationToken)
                        .ConfigureAwait(false);
                }
            }
            string json = responder(request, body);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }
    }
}
