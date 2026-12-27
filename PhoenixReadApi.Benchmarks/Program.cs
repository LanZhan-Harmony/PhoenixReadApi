using System.Diagnostics;
using System.Text;
using PhoenixReadApi;
using PhoenixReadApi.Internal.Contracts.App.Library;
using PhoenixReadApi.Internal.Features.Library;
using PhoenixReadApi.Internal.Features.Search;
using PhoenixReadApi.Internal.Infrastructure.Crypto;
using PhoenixReadApi.Internal.Infrastructure.Http;

// 所有输入均为本地合成数据。预热后统计同一线程上的托管分配。
const string endpoint = "https://example.invalid/play";
const uint timestamp = 1_750_000_000;
DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(timestamp);
string playback = PhoenixReadPlaybackSigner.BuildPlaybackV5Url(
    endpoint,
    "101",
    "202",
    "sample",
    now.ToUnixTimeMilliseconds()
);
Uri uri = new(playback + "&q=%E6%98%A5%E5%A4%A9+test&offset=10");
string query = uri.Query[1..];
byte[] body = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("短剧 sample data ", 32)));
byte[] payload = new byte[96 * 1024];
string chapter = string.Concat(
    Enumerable.Repeat("<p>  春天 &amp; 夏天  </p>\r\n秋天<br/>冬天\r", 200)
);
Drama[] dramas = Enumerable
    .Range(0, 80)
    .Select(i => new Drama
    {
        Title = (i % 4) switch
        {
            0 => $"春天 第{20 - i / 4}季",
            1 => $"来自春天的故事 {i}",
            2 => $"故事 {i}",
            _ => "春天",
        },
    })
    .ToArray();
AppReservationData reservations = new()
{
    Items = Enumerable
        .Range(0, 40)
        .Select(i => new AppReservationItem
        {
            Id = i.ToString(),
            Categories = ["短剧", "剧情", "剧情"],
            Schema = "app://example?book_id=10%2C11%2C10",
        })
        .ToArray(),
};

Measure("App V5 GET", 500, () =>
{
    using HttpRequestMessage request = new(HttpMethod.Get, uri);
    AppRequestV5Signer.Sign(request, uri, [], "101", now);
});
Measure("App V5 POST", 500, () =>
{
    using HttpRequestMessage request = new(HttpMethod.Post, uri);
    AppRequestV5Signer.Sign(request, uri, body, "101", now);
});
Measure("Playback Argus", 1000, () =>
    XArgusSigner.SignPlayback(query, [], timestamp, 123, "42", "101", "202")
);
Measure("Playback GZip", 1000, () => PhoenixReadPlaybackSigner.CompressJavaGzip(body));
Measure("Search 80", 100, () => SearchService.SortSearchDramas([.. dramas], "春天"));
Measure("Chapter 600 lines", 300, () => BookContentCipher.ExtractPlainText(chapter));
Measure("Reservations 40", 500, () => ReservationService.MapReservations(reservations));
Measure("HTTP known 96 KiB", 500, () => ReadResponse(true));
Measure("HTTP unknown 96 KiB", 500, () => ReadResponse(false));

void ReadResponse(bool known)
{
    using HttpResponseMessage response = new()
    {
        Content = new StreamContent(
            known ? new MemoryStream(payload) : new NonSeekableStream(payload)
        ),
    };
    Task<byte[]> read = ResponseReader.ReadBytesAsync(response, payload.Length, default);
    if (!read.IsCompletedSuccessfully)
    {
        throw new InvalidOperationException(
            "内存流必须同步完成才能统计当前线程分配。",
            read.Exception
        );
    }
}

static void Measure(string name, int iterations, Action action)
{
    for (int i = 0; i < 30; i++)
    {
        action();
    }

    long start = Stopwatch.GetTimestamp();
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < iterations; i++)
    {
        action();
    }
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    double micros = Stopwatch.GetElapsedTime(start).TotalMicroseconds / iterations;
    Console.WriteLine($"{name, -24} {bytes / iterations, 10} B/op {micros, 10:F1} us/op");
}

file sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
{
    public override bool CanSeek => false;
}
