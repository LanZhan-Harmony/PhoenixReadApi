using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Book;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Crypto;
using PhoenixReadApi.Internal.Infrastructure.Http;
using PhoenixReadApi.Internal.Infrastructure.Runtime;

namespace PhoenixReadApi.Internal.Features.Book;

/// <summary>书籍正文 V1 内容密钥的协商、内存缓存与会话清理服务，供小说与漫画共用。</summary>
internal sealed class BookKeyService : PhoenixFeatureService, IDisposable
{
    private const int DefaultKeyVersion = 1;
    private const string RegisterKeyPath = "/reading/crypt/registerkey";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<int, byte[]> _keysByVersion = [];
    private string _cachedDeviceId = string.Empty;
    private string _cachedUserId = string.Empty;
    private int _activeKeyVersion;
    private volatile int _keyRegisterTimestamp;
    private bool _disposed;

    internal int KeyRegisterTimestamp => _keyRegisterTimestamp;

    internal BookKeyService(PhoenixReadClientRuntime runtime)
        : base(runtime)
    {
        _appTransport.SessionStore.RegisterSessionClearedCallback(Clear);
    }

    internal async Task<byte[]> GetContentKeyAsync(
        int? requiredKeyVersion,
        bool forceRefresh,
        CancellationToken cancellationToken
    )
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _appTransport
            .DeviceManager.EnsureRegisteredAsync(forceNew: false, cancellationToken)
            .ConfigureAwait(false);

        string deviceId = _appTransport.DeviceManager.DeviceId;
        string userId = _appTransport.SessionStore.UserId;

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (
                !string.Equals(_cachedDeviceId, deviceId, StringComparison.Ordinal)
                || !string.Equals(_cachedUserId, userId, StringComparison.Ordinal)
            )
            {
                ClearUnsafe();
                _cachedDeviceId = deviceId;
                _cachedUserId = userId;
            }

            if (!forceRefresh && TryGetCachedKeyUnsafe(requiredKeyVersion, out byte[]? cached))
            {
                return [.. cached];
            }

            long deviceIdValue = ParseNumericOrZero(deviceId);
            long userIdValue = ParseNumericOrZero(userId);
            AppRegisterKeyPayload payload = new()
            {
                Content = BookContentCipher.CreateRegisterKeyContent(deviceIdValue, userIdValue),
                KeyVersion = DefaultKeyVersion,
            };

            AppResponse<AppRegisterKeyData> response = await _appTransport
                .PostAsync<AppRegisterKeyPayload, AppRegisterKeyData>(
                    RegisterKeyPath,
                    payload,
                    commentRequest: false,
                    cancellationToken,
                    retryMode: AppRequestRetryMode.NoRetry
                )
                .ConfigureAwait(false);

            AppRegisterKeyData data = response.Data
                ?? throw new PhoenixReadApiResponseException(
                    "服务端未返回有效的书籍密钥数据。",
                    RegisterKeyPath
                );

            if (string.IsNullOrWhiteSpace(data.Key))
            {
                throw new PhoenixReadApiResponseException(
                    "服务端未返回兼容的 V1 书籍内容密钥。",
                    RegisterKeyPath
                );
            }

            byte[] contentKey;
            try
            {
                contentKey = BookContentCipher.DecryptRegisterKey(data.Key);
            }
            catch (Exception exception)
                when (exception is FormatException or CryptographicException)
            {
                throw new PhoenixReadApiResponseException(
                    "书籍内容密钥解析失败。",
                    RegisterKeyPath,
                    exception
                );
            }

            int keyVersion = data.KeyVersion > 0 ? data.KeyVersion : DefaultKeyVersion;
            if (_keysByVersion.TryGetValue(keyVersion, out byte[]? previous))
            {
                CryptographicOperations.ZeroMemory(previous);
            }

            _keysByVersion[keyVersion] = contentKey;
            _activeKeyVersion = keyVersion;
            _keyRegisterTimestamp = Math.Max(0, data.KeyRegisterTimestamp);
            return [.. contentKey];
        }
        finally
        {
            _lock.Release();
        }
    }

    internal void Clear()
    {
        if (_disposed)
        {
            return;
        }

        _lock.Wait();
        try
        {
            if (!_disposed)
            {
                ClearUnsafe();
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ClearUnsafe();
        _lock.Dispose();
    }

    private bool TryGetCachedKeyUnsafe(int? requiredKeyVersion, [NotNullWhen(true)] out byte[]? key)
    {
        if (requiredKeyVersion is { } targetVersion && targetVersion > 0)
        {
            return _keysByVersion.TryGetValue(targetVersion, out key);
        }

        if (_activeKeyVersion > 0 && _keysByVersion.TryGetValue(_activeKeyVersion, out key))
        {
            return true;
        }

        key = null;
        return false;
    }

    private void ClearUnsafe()
    {
        foreach (byte[] key in _keysByVersion.Values)
        {
            CryptographicOperations.ZeroMemory(key);
        }

        _keysByVersion.Clear();
        _cachedDeviceId = string.Empty;
        _cachedUserId = string.Empty;
        _activeKeyVersion = 0;
        _keyRegisterTimestamp = 0;
    }

    private static long ParseNumericOrZero(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long parsed)
            ? parsed
            : 0L;
}
