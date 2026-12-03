using Microsoft.Data.Sqlite;

namespace NextinGrc;

/// <summary>
/// Owns the single SQLite connection (encapsulation). Every repository receives this
/// object through its constructor (dependency injection), so tests can pass ":memory:".
/// </summary>
public sealed class Database : IDisposable
{
    public const string DefaultPath = "nextin_grc.db";

    private readonly SqliteConnection _conn;
    private readonly object _lock = new();

    public Database(string path = DefaultPath)
    {
        _conn = new SqliteConnection($"Data Source={path}");
        _conn.Open();
        // Foreign keys must be switched on per connection and cannot change inside a transaction.
        new DbSession(_conn, null).Execute("PRAGMA foreign_keys = ON");
    }

    /// <summary>Creates all tables, views, indexes and triggers from schema.sql.</summary>
    public void InitSchema()
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = EmbeddedResources.ReadText("schema.sql");
            cmd.ExecuteNonQuery();
        }
    }

    public bool IsEmpty() => Convert.ToInt64(QueryOne("SELECT COUNT(*) AS n FROM users")!["n"]) == 0;

    public int Execute(string sql, params object?[] args)
    {
        lock (_lock) return new DbSession(_conn, null).Execute(sql, args);
    }

    public List<Row> Query(string sql, params object?[] args)
    {
        lock (_lock) return new DbSession(_conn, null).Query(sql, args);
    }

    public Row? QueryOne(string sql, params object?[] args)
    {
        lock (_lock) return new DbSession(_conn, null).QueryOne(sql, args);
    }

    /// <summary>Commits when the work finishes; rolls back if anything throws.</summary>
    public T InTransaction<T>(Func<DbSession, T> work)
    {
        lock (_lock)
        {
            using var tx = _conn.BeginTransaction();
            try
            {
                var result = work(new DbSession(_conn, tx));
                tx.Commit();
                return result;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
    }

    public void InTransaction(Action<DbSession> work) =>
        InTransaction<bool>(session => { work(session); return true; });

    public void Dispose() => _conn.Dispose();
}
