namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    public static async Task LoginAsync(SampleContext context, string phone)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        context.Authentication = client.GetAuthenticationState();
        Console.WriteLine($"已有登录会话：{context.Authentication.IsAuthenticated}");

        bool isSessionValid = await client.ValidateSessionAsync(cancellationToken);
        Console.WriteLine($"会话服务端校验有效性：{isSessionValid}");

        if (isSessionValid)
        {
            AuthenticatedUser? currentUser = await TryAsync("GetCurrentUserInfoAsync", () =>
                client.GetCurrentUserInfoAsync(cancellationToken)
            );
            if (currentUser is not null)
            {
                Console.WriteLine(
                    $"  当前登录用户：{currentUser.Name} (ID: {currentUser.Id}), VIP: {currentUser.IsVip}"
                );
            }
        }

        if (!context.Authentication.IsAuthenticated && phone.Length > 0)
        {
            VerificationCodeResult? sent = await TryAsync("SendVerificationCodeAsync", () =>
                client.SendVerificationCodeAsync(phone, cancellationToken)
            );
            if (sent is not null)
            {
                Console.Write("请输入短信验证码：");
                string code = Console.ReadLine()?.Trim() ?? string.Empty;

                if (code.Length > 0)
                {
                    AuthenticatedUser? user = await TryAsync("LoginAsync", () =>
                        client.LoginAsync(phone, code, cancellationToken)
                    );
                    if (user is not null)
                    {
                        Console.WriteLine($"  登录账号：{user.Id} | {user.Name}");
                    }
                }
                else
                {
                    Console.WriteLine("  未提供验证码，继续执行匿名和只读接口。");
                }
            }
        }

        context.Authentication = client.GetAuthenticationState();
        Console.WriteLine($"当前登录状态：{context.Authentication.IsAuthenticated}");

        QrCodeLoginSession? qrSession = await TryAsync("CreateQrCodeLoginAsync", () =>
            client.CreateQrCodeLoginAsync(cancellationToken)
        );
        if (qrSession is not null)
        {
            Console.WriteLine(
                $"  获取到扫码 Token: {qrSession.Token[..Math.Min(16, qrSession.Token.Length)]}..., 有效秒数: {qrSession.ExpiresInSeconds}"
            );
            QrCodeCheckResult? qrStatus = await TryAsync("CheckQrCodeStatusAsync", () =>
                client.CheckQrCodeStatusAsync(qrSession.Token, cancellationToken)
            );
            if (qrStatus is not null)
            {
                Console.WriteLine($"  当前扫码状态：{qrStatus.Status}");
            }
        }
    }
}
