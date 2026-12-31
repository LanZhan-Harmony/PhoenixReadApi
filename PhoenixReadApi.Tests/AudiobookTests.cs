using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>有声听书播放解析、CENC 密钥解码、时间轴与音色字典单元测试。</summary>
public sealed class AudiobookTests
{
    private const string SampleSpadeA = "nLwSxG6JI85zhT//c7AK4HauO+lzrg7TdZwO0XWrP+J0pDypqQ==";
    private const string ExpectedHexKey = "1be760855c48a8c86000eeb8c5bb1010";

    [Test]
    public async Task ResolveAudiobookMediaDecodesSpadeKeyAndEnums()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/reader/audio/playinfo/")
            {
                return JsonResponse(
                    $$$"""
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [
                        {
                          "vid": "v_outer",
                          "item_id": "20001",
                          "quality": 128,
                          "is_encrypt": true,
                          "encryption_key": "{{{SampleSpadeA}}}",
                          "indate": 1798290000,
                          "main_url": "https://cdn.example.com/outer.mp4",
                          "backup_url": "https://cdn2.example.com/outer.mp4",
                          "video_model": "{\"video_id\":\"v_inner\",\"video_duration\":125.5,\"url_expire\":1798299999,\"video_list\":[{\"main_url\":\"https://cdn.example.com/audio.mp4\",\"backup_url\":\"https://cdn2.example.com/audio.mp4\",\"video_meta\":{\"vtype\":\"mp4\",\"codec_type\":\"opus\",\"bitrate\":96000,\"real_bitrate\":107321,\"size\":3485372,\"audio_sample_rate\":24000},\"encrypt_info\":{\"encrypt\":true,\"kid\":\"kid123\",\"spade_a\":\"{{{SampleSpadeA}}}\",\"encryption_method\":\"cenc-aes-ctr\"}}]}"
                        }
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

        AudiobookMedia media = await client.ResolveAudiobookMediaAsync(
            "10001",
            new AudiobookChapter { Id = "20001", Title = "第1章" },
            toneId: 80
        );

        await Assert.That(media.AudiobookId).IsEqualTo("10001");
        await Assert.That(media.ChapterId).IsEqualTo("20001");
        await Assert.That(media.ToneId).IsEqualTo(80);
        await Assert.That(media.AudioResourceId).IsEqualTo("v_inner");
        await Assert.That(media.Url).IsEqualTo("https://cdn.example.com/audio.mp4");
        await Assert.That(media.Container).IsEqualTo(AudioContainer.Mp4);
        await Assert.That(media.Codec).IsEqualTo(AudioCodec.Opus);
        await Assert.That(media.Quality).IsEqualTo(128);
        await Assert.That(media.SampleRate).IsEqualTo(24000);
        await Assert.That(media.Bitrate).IsEqualTo(107321);
        await Assert.That(media.IsEncrypted).IsTrue();
        await Assert.That(media.EncryptionMethod).IsEqualTo("cenc-aes-ctr");
        await Assert.That(media.KeyId).IsEqualTo("kid123");
        await Assert.That(media.DecryptionKey).IsEqualTo(ExpectedHexKey);
        await Assert.That(media.ExpiresAtUnixSeconds).IsEqualTo(1798299999);
    }

    [Test]
    public async Task TimepointsHandlesTitleSentinelAndNullData()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            string query = request.RequestUri?.Query ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/reader/audio/timepoint/")
            {
                if (query.Contains("tone_id=0", StringComparison.Ordinal))
                {
                    return JsonResponse("""{"code":0,"message":"ok","data":null}""");
                }

                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "vid": "v_inner",
                        "content_md5": "md5",
                        "time_points": [
                          {"start_time": 0, "end_time": 2500, "is_title": false, "start_para": 10000, "start_para_off": 0, "end_para": 10000, "end_para_off": 8},
                          {"start_time": 2500, "end_time": 5000, "is_title": false, "start_para": 0, "start_para_off": 0, "end_para": 0, "end_para_off": 15}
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

        IReadOnlyList<AudiobookTimepoint> aiPoints = await client.GetAudiobookTimepointsAsync(
            "10001",
            "20001",
            toneId: 80
        );
        await Assert.That(aiPoints.Count).IsEqualTo(2);
        await Assert.That(aiPoints[0].IsTitle).IsTrue();
        await Assert.That(aiPoints[0].StartParagraphIndex).IsEqualTo(10000);
        await Assert.That(aiPoints[1].IsTitle).IsFalse();
        await Assert.That(aiPoints[1].StartOffsetMs).IsEqualTo(2500);

        IReadOnlyList<AudiobookTimepoint> humanPoints = await client.GetAudiobookTimepointsAsync(
            "10001",
            "20001",
            toneId: 0
        );
        await Assert.That(humanPoints.Count).IsEqualTo(0);
    }

    [Test]
    public async Task BatchTonesAndAudiobookDetailsMapToneEnumsAndIds()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/directory/all_infos/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [
                        {
                          "item_id": "30002",
                          "tts_info": {
                            "tone": [
                              {"id": 82, "title": "升级版", "duration": 10000, "parent_tone_id": 51, "tone_gender": 0},
                              {"id": 4, "title": "成熟大叔音", "duration": 11000, "parent_tone_id": 0, "tone_gender": 1},
                              {"id": 1, "title": "甜美少女音", "duration": 12000, "parent_tone_id": 0, "tone_gender": 2}
                            ]
                          },
                          "offline_tts_tones": [
                            {"id": 118, "title": "成熟大叔离线版", "icon_url": "https://cdn.example.com/icon.png"}
                          ]
                        }
                      ]
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/audio/detail/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "book_id": "10001",
                        "book_name": "测试有声书",
                        "listen_count": 3158,
                        "read_count": 29773,
                        "read_count_all": 6319724,
                        "shelf_cnt_history": 1343513,
                        "tones": "4,1,80",
                        "tts_status": "1"
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/directory/all_items/v")
            {
                return JsonResponse("""{"code":0,"message":"ok","data":{"item_data_list":[]}}""");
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

        IReadOnlyList<AudiobookChapterTones> tones = await client.GetBatchAudiobookTonesAsync([
            "30001",
            "30002",
        ]);
        await Assert.That(tones.Count).IsEqualTo(1);
        await Assert.That(tones[0].ChapterId).IsEqualTo("30002");
        await Assert.That(tones[0].Tones.Count).IsEqualTo(3);
        await Assert.That(tones[0].Tones[0].Gender).IsEqualTo(ToneGender.Unknown);
        await Assert.That(tones[0].Tones[1].Gender).IsEqualTo(ToneGender.Male);
        await Assert.That(tones[0].Tones[2].Gender).IsEqualTo(ToneGender.Female);
        await Assert.That(tones[0].OfflineTones.Count).IsEqualTo(1);
        await Assert.That(tones[0].OfflineTones[0].IsOffline).IsTrue();

        AudiobookDetails details = await client.GetAudiobookDetailsAsync("10001");
        await Assert.That(details.Audiobook.ActiveListenerCount).IsEqualTo(3158);
        await Assert.That(details.Audiobook.TotalListenCount).IsEqualTo(6319724);
        await Assert.That(details.Audiobook.FavoriteCount).IsEqualTo(1343513);
        await Assert.That(details.Audiobook.SupportsTextToSpeech).IsTrue();
        await Assert.That(details.Audiobook.ToneIds.SequenceEqual([4, 1, 80])).IsTrue();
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
