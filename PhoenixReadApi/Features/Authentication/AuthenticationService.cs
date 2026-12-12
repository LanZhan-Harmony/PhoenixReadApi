using System.Globalization;
using System.Text;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Authentication;
using PhoenixReadApi.Internal.Contracts.App.User;
using PhoenixReadApi.Internal.Contracts.Web.Authentication;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Authentication;

/// <summary>负责短信登录和会话状态。</summary>
internal sealed class AuthenticationService : PhoenixFeatureService
{
    private static readonly IReadOnlyList<LoginRegion> s_defaultRegions =
    [
        new()
        {
            Name = "中国大陆",
            Code = "86",
            Iso = "CN",
            MinLength = 11,
            MaxLength = 11,
        },
        new()
        {
            Name = "中國香港",
            Code = "852",
            Iso = "HK",
            MinLength = 8,
            MaxLength = 8,
        },
        new()
        {
            Name = "中國澳門",
            Code = "853",
            Iso = "MO",
            MinLength = 8,
            MaxLength = 8,
        },
        new()
        {
            Name = "中國台灣",
            Code = "886",
            Iso = "TW",
            MinLength = 8,
            MaxLength = 9,
        },
        new()
        {
            Name = "Singapore",
            Code = "65",
            Iso = "SG",
            MinLength = 8,
            MaxLength = 8,
        },
        new()
        {
            Name = "Malaysia",
            Code = "60",
            Iso = "MY",
            MinLength = 9,
            MaxLength = 10,
        },
        new()
        {
            Name = "日本",
            Code = "81",
            Iso = "JP",
            MinLength = 10,
            MaxLength = 10,
        },
        new()
        {
            Name = "대한민국",
            Code = "82",
            Iso = "KR",
            MinLength = 10,
            MaxLength = 10,
        },
        new()
        {
            Name = "الإمارات",
            Code = "971",
            Iso = "AE",
            MinLength = 9,
            MaxLength = 9,
        },
        new()
        {
            Name = "Pilipinas",
            Code = "63",
            Iso = "PH",
            MinLength = 10,
            MaxLength = 10,
        },
        new()
        {
            Name = "កម្ពុជា",
            Code = "855",
            Iso = "KH",
            MinLength = 8,
            MaxLength = 9,
        },
        new()
        {
            Name = "မြန်မာ",
            Code = "95",
            Iso = "MM",
            MinLength = 9,
            MaxLength = 9,
        },
        new()
        {
            Name = "Indonesia",
            Code = "62",
            Iso = "ID",
            MinLength = 9,
            MaxLength = 12,
        },
        new()
        {
            Name = "Việt Nam",
            Code = "84",
            Iso = "VN",
            MinLength = 9,
            MaxLength = 10,
        },
    ];

    private static readonly LoginRegion[] s_regionsByCodeLengthDesc =
    [
        .. s_defaultRegions.OrderByDescending(static r => r.Code.Length),
    ];

    private AuthenticatedUser _user = new();

    internal AuthenticationService(PhoenixReadClientRuntime runtime)
        : base(runtime)
    {
        _user = _appTransport.RestoredUser;
    }

    internal IReadOnlyList<LoginRegion> GetLoginRegions() => s_defaultRegions;

    internal Task<VerificationCodeResult> SendVerificationCodeAsync(
        string phone,
        CancellationToken cancellationToken
    ) => SendVerificationCodeCoreAsync(phone, explicitRegion: null, cancellationToken);

    internal Task<VerificationCodeResult> SendVerificationCodeAsync(
        string phone,
        LoginRegion region,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(region);
        return SendVerificationCodeCoreAsync(phone, region, cancellationToken);
    }

    private async Task<VerificationCodeResult> SendVerificationCodeCoreAsync(
        string phone,
        LoginRegion? explicitRegion,
        CancellationToken cancellationToken
    )
    {
        string formattedMobile = NormalizeAndFormatMobile(phone, explicitRegion);
        AppResponse<AppLoginData> response = await _appTransport
            .PostFormAsync<AppLoginData>(
                "/passport/mobile/send_code/v1/",
                [
                    new("auto_read", "0"),
                    new("account_sdk_source", "app"),
                    new("passport_support_flow", "captcha,verify"),
                    new("unbind_exist", "34"),
                    new("mix_mode", "1"),
                    new("mobile", XorEncode(formattedMobile)),
                    new("is6Digits", "1"),
                    new("type", XorEncode("24")),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);
        AppLoginData data = response.Data ?? new();
        _appTransport.SaveAuthenticationMetadata(data.MobileTicket, data.Mobile, data.RetryTime);
        return new VerificationCodeResult
        {
            Ticket = data.MobileTicket ?? string.Empty,
            RetryAfterSeconds = Math.Max(0, data.RetryTime),
            MaskedPhone = data.Mobile ?? string.Empty,
        };
    }

    internal Task<AuthenticatedUser> LoginAsync(
        string phone,
        string code,
        CancellationToken cancellationToken
    ) => LoginCoreAsync(phone, code, explicitRegion: null, cancellationToken);

    internal Task<AuthenticatedUser> LoginAsync(
        string phone,
        string code,
        LoginRegion region,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(region);
        return LoginCoreAsync(phone, code, region, cancellationToken);
    }

    private async Task<AuthenticatedUser> LoginCoreAsync(
        string phone,
        string code,
        LoginRegion? explicitRegion,
        CancellationToken cancellationToken
    )
    {
        string formattedMobile = NormalizeAndFormatMobile(phone, explicitRegion);
        code = (code ?? string.Empty).Trim();
        if (code.Length is < 4 or > 12 || code.Any(static c => c is < '0' or > '9'))
        {
            throw new ArgumentException("验证码必须是 4 到 12 位数字。", nameof(code));
        }

        AppResponse<AppLoginData> response = await _appTransport
            .PostFormAsync<AppLoginData>(
                "/passport/mobile/sms_login/",
                [
                    new("mobile", XorEncode(formattedMobile)),
                    new("code", XorEncode(code)),
                    new("account_sdk_source", "app"),
                    new("passport_support_flow", "captcha,verify"),
                    new("mix_mode", "1"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);
        AppLoginData data = response.Data ?? new();
        string userId = data.UserId ?? string.Empty;
        if (
            userId.Length == 0
            && (data.SmsCodeKey.Length > 0 || data.Mfa is { SmsCodeKey.Length: > 0 })
        )
        {
            throw new PhoenixReadApiProviderException(
                "登录需要额外的人机验证，请在官方客户端完成验证后重试。",
                "/passport/upsms/verify/",
                "MFA",
                isTransient: false
            );
        }
        if (userId.Length == 0)
        {
            throw new PhoenixReadApiProviderException(
                "短信验证码登录未返回账号信息。",
                "/passport/mobile/sms_login/",
                "LOGIN_FAILED",
                isTransient: false
            );
        }

        _user = new AuthenticatedUser
        {
            Id = userId,
            Name = !string.IsNullOrEmpty(data.Name) ? data.Name : data.ScreenName ?? string.Empty,
            AvatarUrl = data.AvatarUrl ?? string.Empty,
            Description = data.Description ?? string.Empty,
            MaskedPhone = data.Mobile ?? string.Empty,
        };
        _appTransport.SaveAuthenticatedUser(_user);
        return _user;
    }

    internal AuthenticationState GetState() =>
        new() { IsAuthenticated = _appTransport.HasSession, User = _user };

    internal void Logout()
    {
        _appTransport.ClearSession();
        _user = new AuthenticatedUser();
    }

    internal async Task<AuthenticatedUser> GetCurrentUserInfoAsync(
        CancellationToken cancellationToken
    )
    {
        AppResponse<AppCurrentUserInfoData> response = await _appTransport
            .GetAsync<AppCurrentUserInfoData>("/reading/user/info/v1/", [], cancellationToken)
            .ConfigureAwait(false);
        AppCurrentUserInfoData data = response.Data ?? new();
        string reqId = (data.ReqId ?? string.Empty).Trim();
        string rawUserId = (data.UserId ?? string.Empty).Trim();
        string bizUserId = (data.BizUserId ?? string.Empty).Trim();
        string userId =
            reqId != "0" && ValueNormalizer.IsNumericId(reqId) ? reqId
            : rawUserId != "0" && ValueNormalizer.IsNumericId(rawUserId) ? rawUserId
            : bizUserId != "0" && ValueNormalizer.IsNumericId(bizUserId) ? bizUserId
            : string.Empty;
        AuthenticatedUser info = new()
        {
            Id = userId,
            Name = data.UserName,
            AvatarUrl = data.AvatarUrl,
            Description = data.Description,
            MaskedPhone = _user.MaskedPhone,
            Gender = data.Gender,
            IsVip = data.VipInfo.IsVip == "1",
        };

        if (userId.Length > 0)
        {
            _user = info;
            _appTransport.SaveAuthenticatedUser(_user);
        }

        return info;
    }

    internal async Task<bool> ValidateSessionAsync(CancellationToken cancellationToken)
    {
        if (!_appTransport.HasSession)
        {
            return false;
        }

        try
        {
            AuthenticatedUser info = await GetCurrentUserInfoAsync(cancellationToken)
                .ConfigureAwait(false);
            return info.Id.Length > 0;
        }
        catch (PhoenixReadApiException)
        {
            Logout();
            return false;
        }
    }

    internal async Task<QrCodeLoginSession> CreateQrCodeLoginAsync(
        CancellationToken cancellationToken
    )
    {
        WebPassportResponse<WebQrCodeData> response = await _appTransport
            .GetWebPassportJsonAsync<WebQrCodeData>(
                "/passport/web/get_qrcode/",
                [new("next", "https://hongguoduanju.com/")],
                cancellationToken
            )
            .ConfigureAwait(false);
        WebQrCodeData data = response.Data ?? new();
        string token = data.Token.Trim();
        string rawQr = data.QrCode.Trim();
        if (token.Length == 0 || rawQr.Length == 0)
        {
            throw new PhoenixReadApiProviderException(
                "获取网页登录二维码失败，返回数据不完整。",
                "/passport/web/get_qrcode/",
                "EMPTY_QR",
                isTransient: true
            );
        }

        string base64Only = rawQr.Contains("base64,", StringComparison.OrdinalIgnoreCase)
            ? rawQr.Split("base64,")[^1]
            : rawQr;

        byte[] imageBytes;
        try
        {
            imageBytes = Convert.FromBase64String(base64Only);
        }
        catch (FormatException)
        {
            imageBytes = [];
        }

        long rawExpiry = data.ExpireTime;
        long nowSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int expiresInSeconds =
            rawExpiry > 1_000_000_000
                ? (int)Math.Max(0, Math.Min(600, rawExpiry - nowSeconds))
                : (int)Math.Max(0, Math.Min(600, rawExpiry > 0 ? rawExpiry : 180));

        return new QrCodeLoginSession
        {
            Token = token,
            QrCodeBase64 = base64Only,
            QrCodeImageBytes = imageBytes,
            ExpiresInSeconds = expiresInSeconds,
        };
    }

    internal async Task<QrCodeCheckResult> CheckQrCodeStatusAsync(
        string token,
        CancellationToken cancellationToken
    )
    {
        token = (token ?? string.Empty).Trim();
        if (token.Length == 0)
        {
            throw new ArgumentException("扫码凭证 Token 不能为空。", nameof(token));
        }

        WebPassportResponse<WebQrStatusData> response = await _appTransport
            .GetWebPassportJsonAsync<WebQrStatusData>(
                "/passport/web/check_qrconnect/",
                [new("next", "https://hongguoduanju.com/"), new("token", token)],
                cancellationToken
            )
            .ConfigureAwait(false);
        WebQrStatusData data = response.Data ?? new();
        string status = (data.Status ?? string.Empty).Trim();

        if (status is "5" or "expired")
        {
            return new QrCodeCheckResult { Status = QrCodeLoginStatus.Expired };
        }

        if (status is "2" or "scanned")
        {
            return new QrCodeCheckResult { Status = QrCodeLoginStatus.Scanned };
        }

        if (status is "3" or "confirmed")
        {
            if (!string.IsNullOrWhiteSpace(data.RedirectUrl))
            {
                await _appTransport
                    .FollowRedirectAsync(data.RedirectUrl, cancellationToken)
                    .ConfigureAwait(false);
            }

            if (!_appTransport.HasSession)
            {
                throw new PhoenixReadApiAuthenticationException(
                    "网页扫码已确认，但未获取到有效的登录态 Cookie。",
                    "/passport/web/check_qrconnect/",
                    "SESSION_NOT_ESTABLISHED"
                );
            }

            AuthenticatedUser user = await GetCurrentUserInfoAsync(cancellationToken)
                .ConfigureAwait(false);
            if (user.Id.Length == 0)
            {
                throw new PhoenixReadApiAuthenticationException(
                    "网页登录态未通过账号验证，请重新扫码登录。",
                    "/reading/user/info/v1/",
                    "ACCOUNT_INFO_EMPTY"
                );
            }

            return new QrCodeCheckResult { Status = QrCodeLoginStatus.Confirmed, User = user };
        }

        if (data.ErrorCode != 0)
        {
            return new QrCodeCheckResult { Status = QrCodeLoginStatus.Failed };
        }

        return new QrCodeCheckResult { Status = QrCodeLoginStatus.WaitingForScan };
    }

    private static string NormalizeAndFormatMobile(string value, LoginRegion? explicitRegion)
    {
        string cleaned = new([
            .. (value ?? string.Empty).Where(static c =>
                !char.IsWhiteSpace(c) && c is not '-' and not '(' and not ')'
            ),
        ]);

        LoginRegion region;
        string localNumber;

        if (explicitRegion is not null)
        {
            if (
                string.IsNullOrWhiteSpace(explicitRegion.Code)
                || explicitRegion.Code.Any(static c => c is < '0' or > '9')
                || explicitRegion.MinLength <= 0
                || explicitRegion.MaxLength < explicitRegion.MinLength
            )
            {
                throw new ArgumentException("指定的登录地区配置无效。", nameof(explicitRegion));
            }

            region = explicitRegion;
            if (cleaned.StartsWith('+'))
            {
                string prefix = "+" + region.Code;
                if (!cleaned.StartsWith(prefix, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"手机号区号与指定地区 {region.Name} (+{region.Code}) 不匹配。",
                        nameof(value)
                    );
                }

                localNumber = cleaned[prefix.Length..];
            }
            else
            {
                localNumber = cleaned;
            }
        }
        else if (cleaned.StartsWith('+'))
        {
            string digits = cleaned[1..];
            LoginRegion? matched = s_regionsByCodeLengthDesc.FirstOrDefault(r =>
                digits.StartsWith(r.Code, StringComparison.Ordinal)
            );
            if (matched is null)
            {
                throw new ArgumentException("不支持的国际区号。", nameof(value));
            }

            region = matched;
            localNumber = digits[region.Code.Length..];
        }
        else
        {
            region = s_defaultRegions[0];
            localNumber = cleaned;
        }

        if (localNumber.Length == 0 || localNumber.Any(static c => c is < '0' or > '9'))
        {
            throw new ArgumentException(
                $"手机号必须是有效的数字，{region.Name} (+{region.Code}) 应为 {FormatLengthRange(region)} 位数字。",
                nameof(value)
            );
        }

        if (
            SupportsTrunkZero(region.Code)
            && localNumber.StartsWith('0')
            && localNumber.Length - 1 >= region.MinLength
            && localNumber.Length - 1 <= region.MaxLength
        )
        {
            localNumber = localNumber[1..];
        }

        if (localNumber.Length < region.MinLength || localNumber.Length > region.MaxLength)
        {
            throw new ArgumentException(
                $"手机号长度无效，{region.Name} (+{region.Code}) 应为 {FormatLengthRange(region)} 位数字。",
                nameof(value)
            );
        }

        return FormatMobile(region.Code, localNumber);
    }

    private static bool SupportsTrunkZero(string regionCode) =>
        regionCode is not "86" and not "852" and not "853" and not "65";

    private static string FormatLengthRange(LoginRegion region) =>
        region.MinLength == region.MaxLength
            ? region.MinLength.ToString(CultureInfo.InvariantCulture)
            : $"{region.MinLength} 到 {region.MaxLength}";

    private static string FormatMobile(string regionCode, string localNumber) =>
        localNumber.Length switch
        {
            8 => $"+{regionCode}{localNumber[..4]} {localNumber[4..]}",
            >= 9 => $"+{regionCode}{localNumber[..3]} {localNumber[3..7]} {localNumber[7..]}",
            _ => $"+{regionCode}{localNumber}",
        };

    private static string XorEncode(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[index] ^= 5;
        }
        return Convert.ToHexStringLower(bytes);
    }
}
