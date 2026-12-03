namespace NextinGrc;

/// <summary>Read access to the audit log. Rows are written by database triggers and remediation.</summary>
public sealed class AuditRepository
{
    private readonly Database _db;

    public AuditRepository(Database db)
    {
        _db = db;
    }

    public List<Row> Recent(int limit = 20) =>
        _db.Query("SELECT * FROM audit_log ORDER BY log_id DESC LIMIT ?", limit);
}
