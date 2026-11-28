namespace CarMonit.Domain.Contracts;

/// <summary>RuoYi table response with total/rows/code/msg fields.</summary>
public sealed class TableDataInfo
{
    public long Total { get; set; }
    public IReadOnlyList<object?>? Rows { get; set; }
    public int Code { get; set; }
    public string? Msg { get; set; }

    public static TableDataInfo From<T>(IReadOnlyList<T> rows, long total) =>
        new() { Rows = rows.Cast<object?>().ToArray(), Total = total };
}
