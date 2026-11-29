namespace PhoenixReadApi;

/// <summary>书籍搜索结果项（小说、漫画或有声听书的联合类型）。</summary>
public readonly union BookSearchItem(Novel, Comic, Audiobook);
