namespace PhoenixReadApi;

/// <summary>阅读历史中的书籍实体（小说或漫画的联合类型）。</summary>
public readonly union BookHistoryItem(Novel, Comic);
