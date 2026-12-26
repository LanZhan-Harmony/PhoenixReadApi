using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Book;
using PhoenixReadApi.Internal.Contracts.App.Comic;
using PhoenixReadApi.Internal.Features.Shared;
using PhoenixReadApi.Internal.Infrastructure.Crypto;
using PhoenixReadApi.Internal.Infrastructure.Runtime;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Features.Book;

/// <summary>小说与漫画共用的章节正文拉取、V1 解密与漫画图片下载/解密服务。</summary>
internal sealed class BookChapterContentService : PhoenixFeatureService, IDisposable
{
    private const int MaxBatchSize = 20;
    private const string BatchFullPath = "/reading/reader/batch_full/v";
    private const string ComicImageOperation = "comic_image_download";

    private readonly BookKeyService _keyService;

    internal BookChapterContentService(PhoenixReadClientRuntime runtime)
        : base(runtime)
    {
        _keyService = new BookKeyService(runtime);
    }

    internal async Task<NovelChapterContent> GetNovelChapterContentAsync(
        string novelId,
        string chapterId,
        CancellationToken cancellationToken
    )
    {
        (string id, string cid, AppBookChapterContentData dto, string decrypted) =
            await FetchAndDecryptSingleAsync(
                    novelId,
                    nameof(novelId),
                    chapterId,
                    nameof(chapterId),
                    "小说 ID 必须为纯数字。",
                    "章节 ID 必须为纯数字。",
                    "未找到指定的小说章节正文。",
                    "小说章节正文暂不可用",
                    cancellationToken
                )
                .ConfigureAwait(false);
        return MapNovelChapter(id, cid, dto, decrypted);
    }

    internal async Task<IReadOnlyList<NovelChapterContent>> GetBatchNovelChapterContentsAsync(
        string novelId,
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken
    )
    {
        return await FetchAndDecryptBatchAsync(
                novelId,
                nameof(novelId),
                chapterIds,
                nameof(chapterIds),
                "小说 ID 必须为纯数字。",
                "章节 ID 必须为纯数字。",
                MapNovelChapter,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    internal async Task<ComicChapterContent> GetComicChapterContentAsync(
        string comicId,
        string chapterId,
        CancellationToken cancellationToken
    )
    {
        (string id, string cid, AppBookChapterContentData dto, string decrypted) =
            await FetchAndDecryptSingleAsync(
                    comicId,
                    nameof(comicId),
                    chapterId,
                    nameof(chapterId),
                    "漫画 ID 必须为纯数字。",
                    "话次 ID 必须为纯数字。",
                    "未找到指定的漫画话次内容。",
                    "漫画话次内容暂不可用",
                    cancellationToken
                )
                .ConfigureAwait(false);
        return MapComicChapter(id, cid, dto, decrypted);
    }

    internal async Task<IReadOnlyList<ComicChapterContent>> GetBatchComicChapterContentsAsync(
        string comicId,
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken
    )
    {
        return await FetchAndDecryptBatchAsync(
                comicId,
                nameof(comicId),
                chapterIds,
                nameof(chapterIds),
                "漫画 ID 必须为纯数字。",
                "话次 ID 必须为纯数字。",
                MapComicChapter,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    internal async Task<byte[]> DownloadComicImageAsync(
        ComicChapterContent chapter,
        ComicImage image,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(chapter);
        ArgumentNullException.ThrowIfNull(image);

        if (
            !Uri.TryCreate(image.Url, UriKind.Absolute, out Uri? imageUri)
            || (
                !string.Equals(
                    imageUri.Scheme,
                    Uri.UriSchemeHttp,
                    StringComparison.OrdinalIgnoreCase
                )
                && !string.Equals(
                    imageUri.Scheme,
                    Uri.UriSchemeHttps,
                    StringComparison.OrdinalIgnoreCase
                )
            )
        )
        {
            throw new ArgumentException("漫画图片地址必须为有效的 HTTP/HTTPS URL。", nameof(image));
        }

        using HttpRequestMessage request = new(HttpMethod.Get, imageUri);
        request.Headers.TryAddWithoutValidation("User-Agent", _options.UserAgent);

        (HttpResponseMessage response, byte[] bytes) = await Runtime
            .HttpTransport.SendAndReadAsync(request, cancellationToken)
            .ConfigureAwait(false);
        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new PhoenixReadApiHttpException(
                    $"漫画图片下载失败（HTTP {(int)response.StatusCode}）。",
                    ComicImageOperation,
                    (int)response.StatusCode,
                    imageUri,
                    (int)response.StatusCode >= 500
                );
            }

            if (bytes.Length == 0)
            {
                throw new PhoenixReadApiResponseException(
                    "漫画图片响应为空。",
                    ComicImageOperation
                );
            }

            if (!chapter.IsEncrypted)
            {
                return bytes;
            }

            try
            {
                return ComicImageCipher.Decrypt(bytes, chapter.EncryptionKey);
            }
            catch (Exception exception)
                when (exception is FormatException or CryptographicException)
            {
                throw new PhoenixReadApiResponseException(
                    "漫画图片解密失败。",
                    ComicImageOperation,
                    exception
                );
            }
        }
    }

    public void Dispose() => _keyService.Dispose();

    private async Task<(
        string BookId,
        string ChapterId,
        AppBookChapterContentData Dto,
        string Decrypted
    )> FetchAndDecryptSingleAsync(
        string bookId,
        string bookParamName,
        string chapterId,
        string chapterParamName,
        string bookErrorMessage,
        string chapterErrorMessage,
        string missingMessage,
        string errorPrefix,
        CancellationToken cancellationToken
    )
    {
        bookId = NormalizeNumericId(bookId, bookParamName, bookErrorMessage);
        chapterId = NormalizeNumericId(chapterId, chapterParamName, chapterErrorMessage);

        Dictionary<string, AppBookChapterContentData> rawMap = await FetchBatchRawAsync(
                bookId,
                [chapterId],
                cancellationToken
            )
            .ConfigureAwait(false);

        if (!rawMap.TryGetValue(chapterId, out AppBookChapterContentData? dto) || dto is null)
        {
            throw new PhoenixReadApiResponseException(missingMessage, BatchFullPath);
        }

        int itemCode = dto.Code != 0 ? dto.Code : dto.CodeInt32;
        if (itemCode != 0)
        {
            throw new PhoenixReadApiProviderException(
                $"{errorPrefix}（{itemCode}）。",
                BatchFullPath,
                itemCode.ToString(CultureInfo.InvariantCulture),
                isTransient: false
            );
        }

        string decrypted = await DecryptChapterWithRetryAsync(dto, cancellationToken)
            .ConfigureAwait(false);
        return (bookId, chapterId, dto, decrypted);
    }

    private async Task<IReadOnlyList<TResult>> FetchAndDecryptBatchAsync<TResult>(
        string bookId,
        string bookParamName,
        IEnumerable<string> chapterIds,
        string chapterParamName,
        string bookErrorMessage,
        string chapterErrorMessage,
        Func<string, string, AppBookChapterContentData, string, TResult> mapper,
        CancellationToken cancellationToken
    )
    {
        bookId = NormalizeNumericId(bookId, bookParamName, bookErrorMessage);
        ArgumentNullException.ThrowIfNull(chapterIds);

        List<string> normalizedIds = [];
        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (string? raw in chapterIds)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string id = NormalizeNumericId(raw, chapterParamName, chapterErrorMessage);
            if (seen.Add(id))
            {
                normalizedIds.Add(id);
            }
        }

        if (normalizedIds.Count == 0)
        {
            return [];
        }

        List<TResult> results = new(normalizedIds.Count);
        for (int i = 0; i < normalizedIds.Count; i += MaxBatchSize)
        {
            List<string> batch = normalizedIds.GetRange(
                i,
                Math.Min(MaxBatchSize, normalizedIds.Count - i)
            );
            Dictionary<string, AppBookChapterContentData> rawMap = await FetchBatchRawAsync(
                    bookId,
                    batch,
                    cancellationToken
                )
                .ConfigureAwait(false);

            foreach (string id in batch)
            {
                if (!rawMap.TryGetValue(id, out AppBookChapterContentData? dto) || dto is null)
                {
                    continue;
                }

                if (dto.Code != 0 || dto.CodeInt32 != 0)
                {
                    continue;
                }

                string decrypted = await DecryptChapterWithRetryAsync(dto, cancellationToken)
                    .ConfigureAwait(false);
                results.Add(mapper(bookId, id, dto, decrypted));
            }
        }

        return results;
    }

    private async Task<Dictionary<string, AppBookChapterContentData>> FetchBatchRawAsync(
        string bookId,
        IReadOnlyList<string> chapterIds,
        CancellationToken cancellationToken
    )
    {
        // 冷启动时先完成密钥协商，避免服务端按旧密钥加密首次响应导致解密失败。
        byte[] warmupKey = await _keyService
            .GetContentKeyAsync(requiredKeyVersion: null, forceRefresh: false, cancellationToken)
            .ConfigureAwait(false);
        CryptographicOperations.ZeroMemory(warmupKey);

        AppResponse<Dictionary<string, AppBookChapterContentData>> response = await _appTransport
            .GetAsync<Dictionary<string, AppBookChapterContentData>>(
                BatchFullPath,
                [
                    new("item_ids", string.Join(",", chapterIds)),
                    new(
                        "key_register_ts",
                        _keyService.KeyRegisterTimestamp.ToString(CultureInfo.InvariantCulture)
                    ),
                    new("book_id", bookId),
                    new("req_type", "1"),
                ],
                cancellationToken
            )
            .ConfigureAwait(false);

        return response.Data ?? [];
    }

    private async Task<string> DecryptChapterWithRetryAsync(
        AppBookChapterContentData dto,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(dto.Content))
        {
            return string.Empty;
        }

        int? requiredVersion = dto.KeyVersion > 0 ? dto.KeyVersion : null;
        byte[] contentKey = await _keyService
            .GetContentKeyAsync(requiredVersion, forceRefresh: false, cancellationToken)
            .ConfigureAwait(false);
        try
        {
            return BookContentCipher.DecryptChapterContent(
                dto.Content,
                contentKey,
                dto.CompressStatus
            );
        }
        catch (Exception firstException)
            when (firstException
                    is FormatException
                        or CryptographicException
                        or InvalidDataException
            )
        {
            CryptographicOperations.ZeroMemory(contentKey);
            contentKey = await _keyService
                .GetContentKeyAsync(requiredVersion, forceRefresh: true, cancellationToken)
                .ConfigureAwait(false);
            try
            {
                return BookContentCipher.DecryptChapterContent(
                    dto.Content,
                    contentKey,
                    dto.CompressStatus
                );
            }
            catch (Exception retryException)
                when (retryException
                        is FormatException
                            or CryptographicException
                            or InvalidDataException
                )
            {
                throw new PhoenixReadApiResponseException(
                    "章节正文解密或解压失败。",
                    BatchFullPath,
                    retryException
                );
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(contentKey);
        }
    }

    private static NovelChapterContent MapNovelChapter(
        string novelId,
        string chapterId,
        AppBookChapterContentData dto,
        string htmlContent
    ) =>
        new()
        {
            Id = chapterId,
            NovelId = novelId,
            Title = dto.Title,
            HtmlContent = htmlContent,
            Content = BookContentCipher.ExtractPlainText(htmlContent),
            AuthorSpeak = dto.AuthorSpeak,
            ParagraphCount = Math.Max(0, dto.ParagraphsCount),
            ParseMode = dto.ParseMode,
            TextType = dto.TextType,
        };

    private static ComicChapterContent MapComicChapter(
        string comicId,
        string chapterId,
        AppBookChapterContentData dto,
        string jsonContent
    )
    {
        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return new ComicChapterContent
            {
                Id = chapterId,
                ComicId = comicId,
                Title = dto.Title,
            };
        }

        AppComicChapterPayloadData payload;
        try
        {
            payload = JsonAotSerializer.Deserialize<AppComicChapterPayloadData>(jsonContent)
                ?? throw new JsonException("The comic chapter payload was null.");
        }
        catch (JsonException exception)
        {
            throw new PhoenixReadApiDeserializationException(
                "漫画话次内容 JSON 格式异常。",
                BatchFullPath,
                exception
            );
        }

        return new ComicChapterContent
        {
            Id = ValueNormalizer.First(payload.ItemId, chapterId),
            ComicId = comicId,
            Title = dto.Title,
            IsEncrypted = payload.Encrypt,
            EncryptionKey = payload.EncryptKey,
            Images = MapComicImages(payload.PicInfos),
            ThumbnailImages = MapComicImages(payload.LowPicInfos),
        };
    }

    private static IReadOnlyList<ComicImage> MapComicImages(IReadOnlyList<AppComicImageData> items)
    {
        if (items.Count == 0)
        {
            return [];
        }

        List<ComicImage> images = new(items.Count);
        foreach (AppComicImageData item in items)
        {
            if (string.IsNullOrWhiteSpace(item.PicUrl))
            {
                continue;
            }

            images.Add(
                new ComicImage
                {
                    Url = item.PicUrl.Trim(),
                    Width = Math.Max(0, item.Width),
                    Height = Math.Max(0, item.Height),
                    Md5 = item.Md5,
                }
            );
        }

        return images;
    }

    private static string NormalizeNumericId(string value, string paramName, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        string trimmed = value.Trim();
        return ValueNormalizer.IsNumericId(trimmed)
            ? trimmed
            : throw new ArgumentException(message, paramName);
    }
}
