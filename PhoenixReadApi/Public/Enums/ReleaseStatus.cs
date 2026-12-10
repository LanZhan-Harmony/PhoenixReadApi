namespace PhoenixReadApi;

/// <summary>作品连载与上线状态。</summary>
public enum ReleaseStatus
{
    /// <summary>未知或接口未提供可识别的状态。</summary>
    Unknown = 0,

    /// <summary>连载中或更新中。</summary>
    Ongoing = 1,

    /// <summary>已完结。</summary>
    Completed = 2,

    /// <summary>即将上线或待播预约中。</summary>
    Upcoming = 3,
}
