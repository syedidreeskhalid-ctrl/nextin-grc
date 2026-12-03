namespace NextinGrc;

/// <summary>Value object: the result of scoring one user.</summary>
public sealed class RiskAssessment
{
    public RiskAssessment(string userId, int score, RiskLevel level,
                          List<string>? conflictPairs = null,
                          List<string>? accessibleTCodes = null,
                          List<Row>? details = null)
    {
        UserId = userId;
        Score = score;
        Level = level;
        ConflictPairs = conflictPairs ?? new List<string>();
        AccessibleTCodes = accessibleTCodes ?? new List<string>();
        Details = details ?? new List<Row>();
    }

    public string UserId { get; }
    public int Score { get; }
    public RiskLevel Level { get; }
    public List<string> ConflictPairs { get; }
    public List<string> AccessibleTCodes { get; }
    /// <summary>One entry per violated SoD rule.</summary>
    public List<Row> Details { get; }

    public bool HasConflict => ConflictPairs.Count > 0;

    public Row ToDict() => new()
    {
        ["score"] = Score,
        ["level"] = Level.ToString(),
        ["conflict"] = HasConflict,
        ["conflict_pairs"] = ConflictPairs,
        ["accessible_tcodes"] = AccessibleTCodes,
        ["details"] = Details,
    };
}
