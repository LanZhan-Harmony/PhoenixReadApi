using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Authentication;
using PhoenixReadApi.Internal.Contracts.Web.Authentication;
using PhoenixReadApi.Internal.Infrastructure.Crypto;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Infrastructure.Http;

/// <summary>负责处理红果 Passport 认证和表单接口传输。</summary>
internal sealed class PhoenixReadPassportTransport
{
    private readonly PhoenixReadHttpTransport _http;
    private readonly PhoenixReadApiOptions _options;
    private readonly PhoenixReadDeviceManager _deviceManager;
    private readonly PhoenixReadSessionStore _sessionStore;

    internal PhoenixReadPassportTransport(
        PhoenixReadHttpTransport http,
        PhoenixReadApiOptions options,
        PhoenixReadDeviceManager deviceManager,
        PhoenixReadSessionStore sessionStore
    )
    {
        _http = http;
        _options = options;
        _deviceManager = deviceManager;
        _sessionStore = sessionStore;
    }

    /// <summary>发送登录等接口使用的 application/x-www-form-urlencoded 请求。</summary>
    internal Task<AppResponse<TResponse>> PostFormAsync<TResponse>(
        string path,
        IEnumerable<KeyValuePair<string, string>> values,
        CancellationToken cancellationToken
    )
    {
        _sessionStore.EnsureAuthenticationSession();
        KeyValuePair<string, string>[] items = BuildAuthenticationFormValues(path, values);
        string encoded = string.Join(
            '&',
            items.Select(static pair =>
                Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)
            )
        );
        byte[] body = System.Text.Encoding.UTF8.GetBytes(encoded);
        return RetryPolicy.ExecuteAsync(
            (_, token) => SendFormOnceAsync<TResponse>(path, body, token),
            1,
            RetryPolicy.IsTransient,
            cancellationToken
        );
    }

    private async Task<AppResponse<TResponse>> SendFormOnceAsync<TResponse>(
        string path,
        byte[] body,
        CancellationToken cancellationToken
    )
    {
        Uri requestUri = BuildAuthenticationUri(path);
        using HttpRequestMessage request = new(HttpMethod.Post, requestUri);
        request.Headers.TryAddWithoutValidation("User-Agent", _options.UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        request.Headers.TryAddWithoutValidation("X-XS-From-Web", "0");
        request.Headers.TryAddWithoutValidation("Sdk-Version", "2");
        request.Headers.TryAddWithoutValidation("Passport-Sdk-Version", "5051452");
        request.Headers.TryAddWithoutValidation("X-VC-Bdturing-Sdk-Version", "4.0.3.cn");
        request.Headers.TryAddWithoutValidation("lc", "101");
        _sessionStore.ApplySession(request);
        request.Content = new ByteArrayContent(body);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(
            "application/x-www-form-urlencoded"
        )
        {
            CharSet = "utf-8",
        };
        requestUri = AppRequestV5Signer.Sign(
            request,
            requestUri,
            body,
            _deviceManager.DeviceId,
            DateTimeOffset.UtcNow
        );
        using HttpResponseMessage response = await _http
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);
        _sessionStore.CaptureSession(response);
        byte[] bytes = await _http.ReadBodyAsync(response, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _sessionStore.SaveAuthenticationResponseDiagnostic(path, response, bytes);
            if (
                (int)response.StatusCode == 403
                && path.Contains("/passport/", StringComparison.Ordinal)
            )
            {
                throw new PhoenixReadApiAuthenticationException(
                    "登录服务拒绝了当前设备请求，未发送或未接受验证码。",
                    path,
                    "AUTH_REQUIRED"
                );
            }
            throw new PhoenixReadApiHttpException(
                $"红果 App 接口 HTTP {(int)response.StatusCode}。",
                path,
                (int)response.StatusCode,
                requestUri,
                (int)response.StatusCode >= 500
            );
        }

        try
        {
            AppResponse<TResponse> result = JsonAotSerializer.Deserialize<AppResponse<TResponse>>(
                bytes
            ) ?? throw new JsonException("The App response was null.");
            string providerCode = result.Code;
            if (string.IsNullOrWhiteSpace(providerCode))
            {
                providerCode = result.BaseResponse?.StatusCode ?? string.Empty;
            }
            if (!string.IsNullOrWhiteSpace(providerCode) && providerCode != "0")
            {
                throw new PhoenixReadApiProviderException(
                    $"红果 App 接口暂不可用（{Truncate(providerCode, 20)}）。",
                    path,
                    providerCode,
                    isTransient: true
                );
            }
            if (
                path.StartsWith("/passport/", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(result.Message)
                && !string.Equals(result.Message, "success", StringComparison.OrdinalIgnoreCase)
            )
            {
                _sessionStore.SaveAuthenticationResponseDiagnostic(path, response, bytes);
                if (result.Data is AppLoginData loginData)
                {
                    if (
                        loginData.UserId.Length == 0
                        && (
                            loginData.SmsCodeKey.Length > 0
                            || loginData.Mfa is { SmsCodeKey.Length: > 0 }
                        )
                    )
                    {
                        return result;
                    }

                    int errorCode = loginData.ErrorCode != 0 ? loginData.ErrorCode : -1;
                    string message = !string.IsNullOrWhiteSpace(loginData.Description)
                        ? $"{loginData.Description}（错误码 {errorCode}）"
                        : $"红果认证接口返回错误（错误码 {errorCode}）。";
                    throw new PhoenixReadApiAuthenticationException(
                        message,
                        path,
                        errorCode.ToString(CultureInfo.InvariantCulture)
                    );
                }

                throw new PhoenixReadApiAuthenticationException(
                    $"红果认证接口返回错误（{Truncate(result.Message, 32)}）。",
                    path,
                    "AUTH_ERROR"
                );
            }
            return result;
        }
        catch (JsonException exception)
        {
            throw new PhoenixReadApiDeserializationException(
                "红果 App 接口返回格式异常。",
                path,
                exception
            );
        }
    }

    private Uri BuildAuthenticationUri(string path)
    {
        long ticket = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        KeyValuePair<string, string>[] authenticationQuery =
        [
            new("passport-sdk-version", "5051452"),
            new("use_new_token_expire_rule", "true"),
            new("klink_egdi", _deviceManager.KlinkEgdi),
            new("iid", _deviceManager.InstallId),
            new("device_id", _deviceManager.DeviceId),
            new("ac", PhoenixReadDeviceProfile.Access),
            new("channel", PhoenixReadDeviceProfile.Channel),
            new("aid", PhoenixReadDeviceProfile.AidString),
            new("app_name", PhoenixReadDeviceProfile.AppName),
            new(
                "version_code",
                PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
            ),
            new("version_name", PhoenixReadDeviceProfile.VersionName),
            new("device_platform", PhoenixReadDeviceProfile.DevicePlatform),
            new("os", "android"),
            new("ssmix", "a"),
            new("device_type", PhoenixReadDeviceProfile.DeviceModel),
            new("device_brand", PhoenixReadDeviceProfile.DeviceBrand),
            new("language", PhoenixReadDeviceProfile.Language),
            new("os_api", PhoenixReadDeviceProfile.OsApi.ToString(CultureInfo.InvariantCulture)),
            new("os_version", PhoenixReadDeviceProfile.OsVersion),
            new(
                "manifest_version_code",
                PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
            ),
            new("resolution", PhoenixReadDeviceProfile.Resolution),
            new("dpi", PhoenixReadDeviceProfile.Dpi.ToString(CultureInfo.InvariantCulture)),
            new(
                "update_version_code",
                PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
            ),
            new("_rticket", ticket.ToString(CultureInfo.InvariantCulture)),
            new("host_abi", PhoenixReadDeviceProfile.CpuAbi),
            new("dragon_device_type", "phone"),
            new(
                "pv_player",
                PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
            ),
            new("compliance_status", "0"),
            new("need_personal_recommend", "1"),
            new("player_so_load", "1"),
            new("rom_version", PhoenixReadDeviceProfile.RomVersion),
            new("cdid", _deviceManager.Cdid),
            new("okhttp_version", "4.2.243.31-douyin"),
            new("use_store_region_cookie", "1"),
        ];
        return HttpUriHelper.CreateRawUri(
            _options.AuthenticationBaseUri,
            path,
            authenticationQuery
        );
    }

    private KeyValuePair<string, string>[] BuildAuthenticationFormValues(
        string path,
        IEnumerable<KeyValuePair<string, string>> values
    )
    {
        List<KeyValuePair<string, string>> result = [.. values];
        long ticket = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Add("klink_egdi", _deviceManager.KlinkEgdi);
        Add("iid", _deviceManager.InstallId);
        Add("device_id", _deviceManager.DeviceId);
        Add("ac", PhoenixReadDeviceProfile.Access);
        Add("channel", PhoenixReadDeviceProfile.Channel);
        Add("aid", PhoenixReadDeviceProfile.AidString);
        Add("app_name", PhoenixReadDeviceProfile.AppName);
        Add(
            "version_code",
            PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
        );
        Add("version_name", PhoenixReadDeviceProfile.VersionName);
        Add("device_platform", PhoenixReadDeviceProfile.DevicePlatform);
        Add("os", "android");
        Add("ssmix", "a");
        Add("device_type", PhoenixReadDeviceProfile.DeviceModel);
        Add("device_brand", PhoenixReadDeviceProfile.DeviceBrand);
        Add("language", PhoenixReadDeviceProfile.Language);
        Add("os_api", PhoenixReadDeviceProfile.OsApi.ToString(CultureInfo.InvariantCulture));
        Add("os_version", PhoenixReadDeviceProfile.OsVersion);
        Add(
            "manifest_version_code",
            PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
        );
        Add("resolution", PhoenixReadDeviceProfile.Resolution);
        Add("dpi", PhoenixReadDeviceProfile.Dpi.ToString(CultureInfo.InvariantCulture));
        Add(
            "update_version_code",
            PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
        );
        Add("_rticket", ticket.ToString(CultureInfo.InvariantCulture));
        Add("normal_session_cnt_in_day", "1");
        Add("gender", "0");
        Add("cold_start_session_cnt_in_day", "1");
        Add("host_abi", PhoenixReadDeviceProfile.CpuAbi);
        Add("dragon_device_type", "phone");
        Add("sys_mini_window", "0");
        Add(
            "pv_player",
            PhoenixReadDeviceProfile.VersionCode.ToString(CultureInfo.InvariantCulture)
        );
        Add("app_mini_window", "0");
        Add("normal_session_id", _deviceManager.Cdid + "#1");
        Add("compliance_status", "0");
        Add("har_status", "3");
        Add("cold_start_session_id", _deviceManager.Cdid);
        Add("cold_start_session_cnt_in_life", "1");
        Add("charging", "0");
        Add("normal_session_cnt_in_life", "1");
        Add("is_power_save_mode", "0");
        Add("app_dark_mode", "0");
        Add("screen_brightness", "50");
        Add("battery_pct", "100");
        Add("down_speed", "60000");
        Add("sys_dark_mode", "0");
        Add("need_personal_recommend", "1");
        Add("player_so_load", "1");
        Add("font_scale", "100");
        Add("is_android_pad_screen", "1");
        Add("network_type", "4");
        Add("rom_version", "CP2A.260605.012");
        Add("current_volume", "100");
        Add("cdid", _deviceManager.Cdid);
        return [.. result];

        void Add(string key, string value)
        {
            if (!result.Any(pair => string.Equals(pair.Key, key, StringComparison.Ordinal)))
            {
                result.Add(new(key, value));
            }
        }
    }

    internal async Task<WebPassportResponse<TResponse>> GetWebJsonAsync<TResponse>(
        string path,
        IEnumerable<KeyValuePair<string, string>> query,
        CancellationToken cancellationToken
    )
    {
        List<KeyValuePair<string, string>> fullQuery =
        [
            new("aid", "513755"),
            new("passport_jssdk_version", "3.4.10"),
            new("passport_jssdk_type", "normal"),
            new("account_sdk_source", "web"),
            new("is_from_ttaccountsdk", "1"),
            new("language", "zh"),
            .. query,
        ];
        Uri endpoint = HttpUriHelper.CreateRawUri(
            new Uri("https://hongguoduanju.com"),
            path,
            fullQuery
        );
        using HttpRequestMessage request = new(HttpMethod.Get, endpoint);
        request.Headers.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0"
        );
        request.Headers.TryAddWithoutValidation("Referer", "https://hongguoduanju.com/");
        request.Headers.TryAddWithoutValidation("Origin", "https://hongguoduanju.com");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _sessionStore.ApplyWebSession(request);
        using HttpResponseMessage response = await _http
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);
        _sessionStore.CaptureWebSession(response);
        byte[] bytes = await _http.ReadBodyAsync(response, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new PhoenixReadApiHttpException(
                $"红果 Web 认证接口 HTTP {(int)response.StatusCode}。",
                path,
                (int)response.StatusCode,
                endpoint,
                isTransient: (int)response.StatusCode >= 500
            );
        }

        WebPassportResponse<TResponse> result;
        try
        {
            result = JsonAotSerializer.Deserialize<WebPassportResponse<TResponse>>(bytes)
                ?? throw new JsonException("The Web passport response was null.");
        }
        catch (JsonException exception)
        {
            throw new PhoenixReadApiDeserializationException(
                "红果 Web 认证接口返回格式异常。",
                path,
                exception
            );
        }

        if (!string.Equals(result.Message, "success", StringComparison.OrdinalIgnoreCase))
        {
            IWebPassportErrorData? errorData = result.Data as IWebPassportErrorData;
            int errorCode = errorData?.ErrorCode ?? -1;
            string description = errorData?.Description ?? string.Empty;
            string message = !string.IsNullOrWhiteSpace(description)
                ? $"{description}（错误码 {errorCode}）"
                : $"红果 Web 认证接口失败（错误码 {errorCode}）。";
            throw new PhoenixReadApiAuthenticationException(
                message,
                path,
                errorCode.ToString(CultureInfo.InvariantCulture)
            );
        }

        if (result.Data is null)
        {
            throw new PhoenixReadApiProviderException(
                "红果 Web 认证接口返回数据为空。",
                path,
                "EMPTY_DATA",
                isTransient: false
            );
        }

        return result;
    }

    internal async Task FollowRedirectAsync(string redirectUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(redirectUrl))
        {
            return;
        }

        Uri currentUri = new(new Uri("https://hongguoduanju.com"), redirectUrl);
        for (int i = 0; i < 5; i++)
        {
            if (
                currentUri.Scheme != "https"
                || !string.Equals(
                    currentUri.Host,
                    "hongguoduanju.com",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                throw new PhoenixReadApiAuthenticationException(
                    "登录确认跳转到不支持的站点。",
                    "/passport/web/check_qrconnect/",
                    "UNSUPPORTED_REDIRECT_HOST"
                );
            }

            using HttpRequestMessage request = new(HttpMethod.Get, currentUri);
            request.Headers.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0"
            );
            request.Headers.TryAddWithoutValidation("Referer", "https://hongguoduanju.com/");
            _sessionStore.ApplyWebSession(request);
            using HttpResponseMessage response = await _http
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);
            _sessionStore.CaptureWebSession(response);

            if (
                (int)response.StatusCode is 301 or 302 or 303 or 307 or 308
                && response.Headers.Location is not null
            )
            {
                currentUri = new Uri(currentUri, response.Headers.Location);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new PhoenixReadApiHttpException(
                    $"登录确认失败（HTTP {(int)response.StatusCode}）。",
                    currentUri.AbsolutePath,
                    (int)response.StatusCode,
                    currentUri,
                    isTransient: (int)response.StatusCode >= 500
                );
            }

            return;
        }

        throw new PhoenixReadApiAuthenticationException(
            "登录确认跳转次数过多。",
            "/passport/web/check_qrconnect/",
            "TOO_MANY_REDIRECTS"
        );
    }

    private static string Truncate(string value, int length) =>
        value.Length <= length ? value : value[..length];
}
