using Microsoft.Data.Sqlite;

namespace NextinGrc;

/// <summary>
/// Runs SQL either in autocommit mode or inside one transaction.
/// Use '?' placeholders; they are bound in order, so the SQL reads like plain SQL.
/// </summary>
public sealed class DbSession
{
    private readonly SqliteConnection _conn;
    private readonly SqliteTransaction? _tx;

    internal DbSession(SqliteConnection conn, SqliteTransaction? tx)
    {
        _conn = conn;
        _tx = tx;
    }

    /// <summary>Runs a statement that changes data and returns the number of affected rows.</summary>
    public int Execute(string sql, params object?[] args)
    {
        using var cmd = Create(sql, args);
        return cmd.ExecuteNonQuery();
    }

    /// <summary>Runs a query and returns every row.</summary>
    public List<Row> Query(string sql, params object?[] args)
    {
        var rows = new List<Row>();
        using var cmd = Create(sql, args);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var row = new Row();
            for (int i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    public Row? QueryOne(string sql, params object?[] args) => Query(sql, args).FirstOrDefault();

    private SqliteCommand Create(string sql, object?[] args)
    {
        var cmd = _conn.CreateCommand();
        cmd.CommandText = NumberPlaceholders(sql);
        cmd.Transaction = _tx;
        for (int i = 0; i < args.Length; i++)
            cmd.Parameters.AddWithValue($"@p{i}", args[i] ?? DBNull.Value);
        return cmd;
    }

    /// <summary>Turns each '?' into @p0, @p1, ... (our SQL never contains a '?' inside a string).</summary>
    private static string NumberPlaceholders(string sql)
    {
        var sb = new System.Text.StringBuilder();
        int n = 0;
        foreach (char c in sql)
        {
            if (c == '?') sb.Append($"@p{n++}");
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
