using System.Net;
using System.Text;
using PhoenixReadApi.Tests.Common;

namespace PhoenixReadApi.Tests;

/// <summary>
/// 账号认证、扫码登录会话与状态校验相关测试。
/// </summary>
public sealed class AuthenticationTests
{
    [Test]
    public async Task TestGetAuthenticationState_Initial()
    {
        AuthenticationState state = SharedScenario.Client.GetAuthenticationState();

        await Assert.That(state).IsNotNull();
        await Assert.That(state.IsAuthenticated).IsFalse();
        await Assert.That(state.User).IsNotNull();
        await Assert.That(state.User.Id).IsEmpty();
        await Assert.That(state.User.Name).IsNotNull();
        await Assert.That(state.User.AvatarUrl).IsNotNull();
        await Assert.That(state.User.Description).IsNotNull();
        await Assert.That(state.User.MaskedPhone).IsNotNull();
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestValidateSessionAsync()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();

        // 匿名状态下主动校验会话有效性应返回 false
        bool isValid = await SharedScenario.Client.ValidateSessionAsync(timeout.Token);
        await Assert.That(isValid).IsFalse();
    }

    [Test, NotInParallel("phoenix-read-api")]
    public async Task TestQrCodeLoginFlow()
    {
        using CancellationTokenSource timeout = SharedScenario.CreateTimeout();

        // 1. 创建扫码登录会话
        QrCodeLoginSession qrSession = await SharedScenario.Client.CreateQrCodeLoginAsync(
            timeout.Token
        );

        await Assert.That(qrSession).IsNotNull();
        await Assert.That(string.IsNullOrWhiteSpace(qrSession.Token)).IsFalse();
        await Assert.That(string.IsNullOrWhiteSpace(qrSession.QrCodeBase64)).IsFalse();
        await Assert.That(qrSession.QrCodeImageBytes).IsNotNull();
        await Assert.That(qrSession.QrCodeImageBytes.Length > 0).IsTrue();
        await Assert.That(qrSession.ExpiresInSeconds > 0).IsTrue();

        // 2. 检查扫码登录状态
        QrCodeCheckResult statusResult = await SharedScenario.Client.CheckQrCodeStatusAsync(
            qrSession.Token,
            timeout.Token
        );

        await Assert.That(statusResult).IsNotNull();
        await Assert.That(Enum.IsDefined(typeof(QrCodeLoginStatus), statusResult.Status)).IsTrue();
        await Assert
            .That(
                statusResult.Status == QrCodeLoginStatus.WaitingForScan
                    || statusResult.Status == QrCodeLoginStatus.Scanned
                    || statusResult.Status == QrCodeLoginStatus.Expired
            )
            .IsTrue();
    }

    [Test]
    public async Task TestLogout_SafeMultipleCalls()
    {
        SharedScenario.Client.Logout();
        SharedScenario.Client.Logout();

        AuthenticationState state = SharedScenario.Client.GetAuthenticationState();
        await Assert.That(state.IsAuthenticated).IsFalse();
    }

    [Test]
    public async Task TestAuthenticationValidation_Arguments()
    {
        // 空手机号验证码发送
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.SendVerificationCodeAsync("");
            })
            .Throws<ArgumentException>();

        // 空手机号登录
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.LoginAsync("", "1234");
            })
            .Throws<ArgumentException>();

        // 空验证码登录
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.LoginAsync("13800000000", "");
            })
            .Throws<ArgumentException>();

        // 空 Token 扫码检查
        await Assert
            .That(async () =>
            {
                await SharedScenario.Client.CheckQrCodeStatusAsync("");
            })
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task TestQrCodeLogin_ConfirmedFlowAndSessionCookies()
    {
        bool sawCsrfHeaderOnPoll = false;
        bool sawSessionCookieOnRedirect2 = false;
        bool sawSessionCookieOnUserInfo = false;
        bool preservedDeviceTtreq = false;

        using QrMockHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/passport/web/get_qrcode/")
            {
                HttpResponseMessage res = JsonResponse(
                    """{"message":"success","data":{"token":"qr_tok_1","qrcode":"data:image/png;base64,AQID","expire_time":180}}"""
                );
                res.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "passport_csrf_token=csrf123; Path=/; HttpOnly"
                );
                return res;
            }

            if (path == "/passport/web/check_qrconnect/")
            {
                sawCsrfHeaderOnPoll =
                    request.Headers.TryGetValues(
                        "x-tt-passport-csrf-token",
                        out IEnumerable<string>? vals
                    ) && vals.Contains("csrf123", StringComparer.Ordinal);
                return JsonResponse(
                    """{"message":"success","data":{"status":"3","redirect_url":"/passport/web/redirect_confirm/?ticket=abc"}}"""
                );
            }

            if (path == "/passport/web/redirect_confirm/")
            {
                HttpResponseMessage res = new(HttpStatusCode.Found);
                res.Headers.Location = new Uri("https://hongguoduanju.com/passport/web/final/");
                res.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "sessionid=web_session_abc; Path=/; HttpOnly"
                );
                res.Headers.TryAddWithoutValidation("Set-Cookie", "ttreq=evil_override; Path=/");
                return res;
            }

            if (path == "/passport/web/final/")
            {
                string cookie = request.Headers.TryGetValues("Cookie", out IEnumerable<string>? c)
                    ? string.Join("; ", c)
                    : string.Empty;
                sawSessionCookieOnRedirect2 = cookie.Contains(
                    "sessionid=web_session_abc",
                    StringComparison.Ordinal
                );
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("ok", Encoding.UTF8, "text/plain"),
                };
            }

            if (path.Contains("/service/2/device_register/", StringComparison.Ordinal))
            {
                return JsonResponse(
                    """{"device_id":"1234567890123456","install_id":"6543210987654321","device_id_str":"1234567890123456","install_id_str":"6543210987654321"}"""
                );
            }

            if (path == "/reading/user/info/v1/")
            {
                string cookie = request.Headers.TryGetValues("Cookie", out IEnumerable<string>? c)
                    ? string.Join("; ", c)
                    : string.Empty;
                sawSessionCookieOnUserInfo = cookie.Contains(
                    "sessionid=web_session_abc",
                    StringComparison.Ordinal
                );
                preservedDeviceTtreq = !cookie.Contains(
                    "ttreq=evil_override",
                    StringComparison.Ordinal
                );
                return JsonResponse(
                    """{"code":0,"message":"success","data":{"user_id":"#c1967_MTk2NzE5NjcxOTY3MTk2Ny6D/Xv+vyqzSLHTsoFRd5A7MwU0JruPYh0toZIxET2r","biz_user_id":"9001","user_name":"扫码测试用户","avatar_url":"https://example.com/a.png","description":"简介","gender":1,"vip_info":{"is_vip":"1"}}}"""
                );
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using HttpClient http = new(handler);
        using PhoenixReadApiClient client = new(http);

        QrCodeLoginSession session = await client.CreateQrCodeLoginAsync();
        await Assert.That(session.Token).IsEqualTo("qr_tok_1");
        await Assert.That(session.QrCodeImageBytes.SequenceEqual(new byte[] { 1, 2, 3 })).IsTrue();

        QrCodeCheckResult check = await client.CheckQrCodeStatusAsync(session.Token);

        await Assert.That(sawCsrfHeaderOnPoll).IsTrue();
        await Assert.That(sawSessionCookieOnRedirect2).IsTrue();
        await Assert.That(sawSessionCookieOnUserInfo).IsTrue();
        await Assert.That(preservedDeviceTtreq).IsTrue();
        await Assert.That(check.Status).IsEqualTo(QrCodeLoginStatus.Confirmed);
        await Assert.That(check.User).IsNotNull();
        await Assert.That(check.User!.Id).IsEqualTo("9001");
        await Assert.That(check.User.Name).IsEqualTo("扫码测试用户");
        await Assert.That(check.User.IsVip).IsTrue();
        await Assert.That(client.GetAuthenticationState().IsAuthenticated).IsTrue();
        await Assert.That(await client.ValidateSessionAsync()).IsTrue();
    }

    [Test]
    public async Task TestQrCodeLogin_ErrorMessageThrowsAuthenticationException()
    {
        using QrMockHandler handler = new(_ =>
            JsonResponse(
                """{"message":"error","data":{"error_code":1001,"description":"二维码凭证无效"}}"""
            )
        );
        using HttpClient http = new(handler);
        using PhoenixReadApiClient client = new(http);

        await Assert
            .That(async () => await client.CheckQrCodeStatusAsync("bad_token"))
            .Throws<PhoenixReadApiAuthenticationException>();
    }

    [Test]
    public async Task TestQrCodeLogin_UnsupportedRedirectHostThrows()
    {
        using QrMockHandler handler = new(_ =>
            JsonResponse(
                """{"message":"success","data":{"status":"3","redirect_url":"https://evil.example.com/steal"}}"""
            )
        );
        using HttpClient http = new(handler);
        using PhoenixReadApiClient client = new(http);

        await Assert
            .That(async () => await client.CheckQrCodeStatusAsync("tok_redirect"))
            .Throws<PhoenixReadApiAuthenticationException>();
    }

    [Test]
    public async Task TestSmsLogin_SuccessAndSingleRticket()
    {
        int rticketCount = 0;

        using QrMockHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/service/2/device_register/", StringComparison.Ordinal))
            {
                return JsonResponse(
                    """{"device_id":"1234567890123456","install_id":"6543210987654321","device_id_str":"1234567890123456","install_id_str":"6543210987654321"}"""
                );
            }

            if (path == "/passport/mobile/sms_login/")
            {
                string query = request.RequestUri?.Query ?? string.Empty;
                rticketCount = query.Split("_rticket=", StringSplitOptions.None).Length - 1;
                HttpResponseMessage res = JsonResponse(
                    """{"data":{"user_id":2996637849889472,"user_id_str":"2996637849889472","name":"用户8120615672329","mobile":"152******54"},"message":"success"}"""
                );
                res.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "sessionid=sms_sess_1; Path=/; HttpOnly"
                );
                return res;
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using HttpClient http = new(handler);
        using PhoenixReadApiClient client = new(http);

        AuthenticatedUser user = await client.LoginAsync("15200000054", "772626");

        await Assert.That(rticketCount).IsEqualTo(1);
        await Assert.That(user.Id).IsEqualTo("2996637849889472");
        await Assert.That(user.Name).IsEqualTo("用户8120615672329");
        await Assert.That(client.GetAuthenticationState().IsAuthenticated).IsTrue();
    }

    [Test]
    public async Task TestSmsLogin_ErrorMessageThrowsDetailedAuthenticationException()
    {
        using QrMockHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/service/2/device_register/", StringComparison.Ordinal))
            {
                return JsonResponse(
                    """{"device_id":"1234567890123456","install_id":"6543210987654321","device_id_str":"1234567890123456","install_id_str":"6543210987654321"}"""
                );
            }

            if (path == "/passport/mobile/sms_login/")
            {
                return JsonResponse(
                    """{"message":"error","data":{"error_code":1009,"description":"验证码错误"}}"""
                );
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using HttpClient http = new(handler);
        using PhoenixReadApiClient client = new(http);

        PhoenixReadApiAuthenticationException? thrown = null;
        try
        {
            await client.LoginAsync("15200000054", "000000");
        }
        catch (PhoenixReadApiAuthenticationException exception)
        {
            thrown = exception;
        }

        await Assert.That(thrown).IsNotNull();
        await Assert.That(thrown!.ProviderCode).IsEqualTo("1009");
        await Assert.That(thrown.Message.Contains("验证码错误", StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    public async Task TestSmsLogin_MfaTopLevelSmsCodeKeyThrowsMfaAndSyncsCsrf()
    {
        bool csrfMatched = false;

        using QrMockHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/service/2/device_register/", StringComparison.Ordinal))
            {
                return JsonResponse(
                    """{"device_id":"1234567890123456","install_id":"6543210987654321","device_id_str":"1234567890123456","install_id_str":"6543210987654321"}"""
                );
            }

            if (path == "/passport/mobile/sms_login/")
            {
                string headerCsrf = request.Headers.TryGetValues(
                    "x-tt-passport-csrf-token",
                    out IEnumerable<string>? hVals
                )
                    ? hVals.FirstOrDefault() ?? string.Empty
                    : string.Empty;
                string cookie = request.Headers.TryGetValues(
                    "Cookie",
                    out IEnumerable<string>? cVals
                )
                    ? string.Join("; ", cVals)
                    : string.Empty;
                csrfMatched =
                    headerCsrf.Length > 0
                    && cookie.Contains(
                        $"passport_csrf_token={headerCsrf}",
                        StringComparison.Ordinal
                    );

                return JsonResponse(
                    """{"data":{"description":"为保证账号安全，暂不支持此操作","error_code":2046,"sms_code_key":"e86bc073fd8931f4a3a003476e0cb26c"},"message":"error"}"""
                );
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using HttpClient http = new(handler);
        using PhoenixReadApiClient client = new(http);

        PhoenixReadApiProviderException? thrown = null;
        try
        {
            await client.LoginAsync("15200000054", "123456");
        }
        catch (PhoenixReadApiProviderException exception)
        {
            thrown = exception;
        }

        await Assert.That(csrfMatched).IsTrue();
        await Assert.That(thrown).IsNotNull();
        await Assert.That(thrown!.ProviderCode).IsEqualTo("MFA");
    }

    [Test]
    public async Task TestSendVerificationCodeAndLoginAsync_SupportsAllRegionsAndTrunkZero()
    {
        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        List<string> sentMobiles = [];
        List<string> loginMobiles = [];

        using CaptureFormHandler handler = new(
            (req, body) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return JsonResponse(registerJson);
                }
                if (path.Contains("/passport/mobile/send_code/"))
                {
                    string mobile = ExtractFormValue(body, "mobile");
                    sentMobiles.Add(mobile);
                    return JsonResponse(
                        """{"message":"success","data":{"mobile_ticket":"ticket-1","retry_time":60,"mobile":"masked"}}"""
                    );
                }
                if (path.Contains("/passport/mobile/sms_login/"))
                {
                    string mobile = ExtractFormValue(body, "mobile");
                    loginMobiles.Add(mobile);
                    return JsonResponse(
                        """{"message":"success","data":{"user_id_str":"10001","name":"测试用户"}}"""
                    );
                }
                return JsonResponse("""{"code":0,"message":"success","data":{}}""");
            }
        );

        using HttpClient http = new(handler);
        using PhoenixReadApiClient client = new(http);
        IReadOnlyList<LoginRegion> regions = client.GetLoginRegions();
        LoginRegion twRegion = regions.First(r => r.Iso == "TW");
        LoginRegion myRegion = regions.First(r => r.Iso == "MY");

        // 1. 香港 +852 (8位: +8529123 4567 -> Reqable id=11)
        await client.SendVerificationCodeAsync("+852 91234567");
        // 2. 澳门 +853 (8位: +8536612 3456 -> Reqable id=14)
        await client.SendVerificationCodeAsync("+853 66123456");
        // 3. 日本 +81 (10位: +81901 2345 678 -> Reqable id=15)
        await client.SendVerificationCodeAsync("+81 9012345678");
        // 4. 台湾 +886 (9位: +886912 3456 78 -> Reqable id=24，含前导 0 归一化)
        await client.SendVerificationCodeAsync("+886 0912-345-678");
        // 5. 大陆 +86 (11位: +86111 1111 1111 -> Reqable id=27)
        await client.SendVerificationCodeAsync("11111111111");
        // 6. 显式传入 LoginRegion (台湾 0912345678、马来西亚 0123456789)
        await client.SendVerificationCodeAsync("0912345678", twRegion);
        await client.SendVerificationCodeAsync("0123456789", myRegion);

        await Assert.That(sentMobiles[0]).IsEqualTo("2e3d30373c3437362531303332");
        await Assert.That(sentMobiles[1]).IsEqualTo("2e3d3036333334372536313033");
        await Assert.That(sentMobiles[2]).IsEqualTo("2e3d343c353425373631302533323d");
        await Assert.That(sentMobiles[3]).IsEqualTo("2e3d3d333c3437253631303325323d");
        await Assert.That(sentMobiles[4]).IsEqualTo("2e3d3334343425343434342534343434");
        await Assert.That(sentMobiles[5]).IsEqualTo("2e3d3d333c3437253631303325323d");
        await Assert.That(sentMobiles[6]).IsEqualTo("2e33353437362531303332253d3c");

        AuthenticatedUser user = await client.LoginAsync("0912345678", "123456", twRegion);
        await Assert.That(user.Id).IsEqualTo("10001");
        await Assert.That(loginMobiles[0]).IsEqualTo("2e3d3d333c3437253631303325323d");

        // 边界异常校验：未知区号、区号与指定地区不匹配、长度不匹配
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.SendVerificationCodeAsync("+999 12345678")
        );
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.SendVerificationCodeAsync("+852 91234567", twRegion)
        );
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.SendVerificationCodeAsync("+852 1234567")
        );
    }

    private static string ExtractFormValue(string body, string key)
    {
        foreach (string part in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = part.Split('=', 2);
            if (kv.Length == 2 && Uri.UnescapeDataString(kv[0]) == key)
            {
                return Uri.UnescapeDataString(kv[1]);
            }
        }
        return string.Empty;
    }

    private sealed class CaptureFormHandler(
        Func<HttpRequestMessage, string, HttpResponseMessage> responder
    ) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            string body = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
                : string.Empty;
            return responder(request, body);
        }
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class QrMockHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}
