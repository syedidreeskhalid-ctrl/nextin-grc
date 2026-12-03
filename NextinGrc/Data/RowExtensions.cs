namespace NextinGrc;

/// <summary>Typed access to a database row, so repositories do not repeat casts.</summary>
public static class RowExtensions
{
    public static string Str(this Row row, string column) => Convert.ToString(row[column]) ?? string.Empty;

    public static string? StrOrNull(this Row row, string column) =>
        row[column] is null ? null : Convert.ToString(row[column]);

    public static int Int(this Row row, string column) => Convert.ToInt32(row[column]);
}
