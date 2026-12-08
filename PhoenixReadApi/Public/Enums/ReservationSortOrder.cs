namespace PhoenixReadApi;

/// <summary>待播预约列表排序方式。</summary>
public enum ReservationSortOrder
{
    /// <summary>最高期待（默认排序）。</summary>
    MostExpected = 0,

    /// <summary>最快上线。</summary>
    FastestOnline = 1,

    /// <summary>最新可约。</summary>
    NewestAvailable = 2,
}
