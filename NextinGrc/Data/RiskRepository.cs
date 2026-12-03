namespace NextinGrc;

/// <summary>Risk history, current violations and remediation records.</summary>
public sealed class RiskRepository
{
    private readonly Database _db;

    public RiskRepository(Database db)
    {
        _db = db;
    }

    /// <summary>Stores one complete scan in a single transaction.</summary>
    public void SaveScan(List<RiskAssessment> assessments, List<(string UserId, int RuleId, int Weight)> violations)
    {
        _db.InTransaction(tx =>
        {
            foreach (var a in assessments)
                tx.Execute("INSERT INTO risk_assessments(user_id, score, level) VALUES (?,?,?)",
                           a.UserId, a.Score, a.Level.ToString());

            // Violations that no longer exist are removed; the current ones are inserted again.
            tx.Execute("DELETE FROM sod_violations");
            foreach (var v in violations)
                tx.Execute("INSERT INTO sod_violations(user_id, rule_id, weight) VALUES (?,?,?)",
                           v.UserId, v.RuleId, v.Weight);
        });
    }

    public List<Row> History(string userId) =>
        _db.Query("SELECT score, level, assessed_at FROM risk_assessments WHERE user_id = ? ORDER BY assessment_id",
                  userId);

    public void RecordRemediation(string userId, string action, int before, int after, string note)
    {
        _db.InTransaction(tx =>
        {
            tx.Execute("INSERT INTO remediation_actions(user_id, action_type, before_score, after_score, note) VALUES (?,?,?,?,?)",
                       userId, action, before, after, note);
            tx.Execute("UPDATE sod_violations SET status = 'REMEDIATION_APPLIED' WHERE user_id = ?", userId);
            tx.Execute("INSERT INTO audit_log(table_name, record_key, operation, details) VALUES (?,?,?,?)",
                       "remediation_actions", userId, "REMEDIATE", $"{action}: {before} -> {after}");
        });
    }

    public int RemediationCount() =>
        Convert.ToInt32(_db.QueryOne("SELECT COUNT(*) AS n FROM remediation_actions")!["n"]);

    public List<Row> Remediations(string? userId = null) => userId is null
        ? _db.Query("SELECT * FROM remediation_actions ORDER BY action_id DESC")
        : _db.Query("SELECT * FROM remediation_actions WHERE user_id = ? ORDER BY action_id DESC", userId);
}
