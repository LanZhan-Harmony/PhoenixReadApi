using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

/// <summary>漫画详情接口（<c>comic_detail/v</c>）附带的推荐漫画与同类小说容器。</summary>
internal sealed class AppComicRecData
{
    [JsonPropertyName("rec_comic_data")]
    public IReadOnlyList<AppBookDetailInfoDto> RecComicData { get; init; } = [];

    [JsonPropertyName("rec_book_data")]
    public IReadOnlyList<AppBookDetailInfoDto> RecBookData { get; init; } = [];
}
