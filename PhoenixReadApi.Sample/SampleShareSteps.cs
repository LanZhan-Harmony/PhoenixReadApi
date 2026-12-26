namespace PhoenixReadApi.Sample;

internal static partial class SampleSteps
{
    public static async Task RunShareAsync(SampleContext context)
    {
        PhoenixReadApiClient client = context.Client;
        CancellationToken cancellationToken = context.CancellationToken;

        ShareLink? share = await TryWhenIdsAsync(
            "CreateShareLinkAsync",
            context.DramaId,
            context.VideoId,
            (drama, video) =>
                client.CreateShareLinkAsync(ShareTarget.FromDrama(drama, video), cancellationToken)
        );
        if (share is not null)
        {
            Console.WriteLine($"  分享：{share.Url}");
        }

        try
        {
            ShareLinkTarget? parsedShare = await client.ResolveShareLinkAsync(
                share is { ShortUrl.Length: > 0 }
                    ? share.ShortUrl
                    : $"https://hongguoduanju.com/?series_id={context.DramaId}&video_id={context.VideoId}",
                cancellationToken
            );
            if (parsedShare is { Value: DramaShareTarget dramaTarget })
            {
                Console.WriteLine($"  分享解析：{dramaTarget.DramaId}/{dramaTarget.VideoId}");
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine($"  ResolveShareLinkAsync 失败：{exception.Message}");
        }
    }
}
