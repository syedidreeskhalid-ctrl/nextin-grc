namespace NextinGrc;

/// <summary>
/// SoD detection, risk scoring and remediation.
/// Score = sum of SoD conflict weights (40 critical pair, 25 otherwise)
///         + 10 per accessible CRITICAL t-code + 5 per accessible HIGH t-code (capped at 100).
/// </summary>
public sealed class RiskEngine
{
    public static readonly IReadOnlyDictionary<string, RemediationStrategy> Strategies =
        new RemediationStrategy[] { new RoleRedesign(), new DualControl(), new Monitoring(), new AuditTrail() }
            .ToDictionary(s => s.Key);

    private const string RemediationNote = "Estimated post-remediation score. Full re-audit recommended.";

    private readonly GraphEngine _graph;
    private readonly SoDRuleRepository _ruleRepo;
    private readonly RiskRepository _riskRepo;
    private List<SoDRule> _rules;

    public RiskEngine(GraphEngine graph, SoDRuleRepository ruleRepo, RiskRepository riskRepo)
    {
        _graph = graph;
        _ruleRepo = ruleRepo;
        _riskRepo = riskRepo;
        _rules = ruleRepo.GetAll();
    }

    /// <summary>Call after the database has changed.</summary>
    public void Refresh()
    {
        _graph.Refresh();
        _rules = _ruleRepo.GetAll();
    }

    // ── scoring ──────────────────────────────────────────────────────
    public RiskAssessment CalculateRiskScore(string userId)
    {
        if (!_graph.HasNode(userId))
            return new RiskAssessment(userId, 0, RiskLevel.LOW);

        var tcodes = _graph.TCodeInfo;
        var accessible = _graph.AccessibleTCodes(userId);
        int score = 0;
        var pairs = new List<string>();
        var details = new List<Row>();

        foreach (var rule in _rules)
        {
            if (!rule.IsViolatedBy(accessible)) continue;

            int weight = rule.ConflictWeight(tcodes);
            score += weight;
            pairs.Add(rule.Label);

            var a = tcodes.GetValueOrDefault(rule.TCodeA);
            var b = tcodes.GetValueOrDefault(rule.TCodeB);
            details.Add(new Row
            {
                ["rule"] = $"{rule.TCodeA} + {rule.TCodeB}",
                ["rule_id"] = rule.RuleId,
                ["risk_type"] = rule.RiskType,
                ["sensitivity"] = $"{a?.Sensitivity.ToString() ?? "LOW"} / {b?.Sensitivity.ToString() ?? "LOW"}",
                ["weight"] = weight,
                ["description"] = $"User can both {a?.Name ?? rule.TCodeA} AND {b?.Name ?? rule.TCodeB}",
            });
        }

        foreach (var code in accessible)
        {
            var sens = tcodes.GetValueOrDefault(code)?.Sensitivity ?? Sensitivity.LOW;
            if (sens == Sensitivity.CRITICAL) score += 10;
            else if (sens == Sensitivity.HIGH) score += 5;
        }

        score = Math.Min(100, score);
        return new RiskAssessment(
            userId, score, RiskLevelRules.FromScore(score),
            pairs,
            accessible.OrderBy(c => c, StringComparer.Ordinal).ToList(),
            details);
    }

    /// <summary>Every SoD violation, worst first.</summary>
    public List<Row> DetectAllConflicts()
    {
        var conflicts = new List<Row>();
        foreach (var uid in _graph.NodesOfType("user"))
        {
            var result = CalculateRiskScore(uid);
            if (!result.HasConflict) continue;

            string algorithm = result.Score >= 85 ? "A*" : result.Score >= 70 ? "DFS" : "BFS";
            foreach (var pair in result.ConflictPairs)
            {
                conflicts.Add(new Row
                {
                    ["user_id"] = uid,
                    ["conflict"] = pair,
                    ["score"] = result.Score,
                    ["level"] = result.Level.ToString(),
                    ["algorithm"] = algorithm,
                    ["details"] = result.Details,
                });
            }
        }
        return conflicts.OrderByDescending(c => (int)c["score"]!).ToList();
    }

    /// <summary>Scores every user and stores the results and violations in the database.</summary>
    public Row RunFullScan()
    {
        var assessments = new List<RiskAssessment>();
        var violations = new List<(string UserId, int RuleId, int Weight)>();

        foreach (var uid in _graph.NodesOfType("user").OrderBy(u => u, StringComparer.Ordinal))
        {
            var result = CalculateRiskScore(uid);
            assessments.Add(result);
            foreach (var d in result.Details)
                violations.Add((uid, (int)d["rule_id"]!, (int)d["weight"]!));
        }

        _riskRepo.SaveScan(assessments, violations);
        return new Row { ["users_scanned"] = assessments.Count, ["violations"] = violations.Count };
    }

    // ── remediation ──────────────────────────────────────────────────
    public static string RecommendAction(int score) =>
        score >= 85 ? Strategies["role_redesign"].ShortLabel :
        score >= 61 ? Strategies["dual_control"].ShortLabel :
        score >= 31 ? Strategies["monitor"].ShortLabel :
        Strategies["audit_trail"].ShortLabel;

    public Row ApplyRemediation(string userId, string? action)
    {
        if (!_graph.HasNode(userId))
            throw new NotFoundException($"User {userId} not found");

        var strategy = Strategies.GetValueOrDefault(action ?? "monitor") ?? Strategies["monitor"];
        var before = CalculateRiskScore(userId);
        int afterScore = strategy.Estimate(before.Score);

        _riskRepo.RecordRemediation(userId, strategy.Key, before.Score, afterScore, RemediationNote);

        return new Row
        {
            ["action_label"] = strategy.Label,
            ["before_score"] = before.Score,
            ["before_level"] = before.Level.ToString(),
            ["estimated_after_score"] = afterScore,
            ["estimated_after_level"] = RiskLevelRules.FromScore(afterScore).ToString(),
            ["reduction"] = before.Score - afterScore,
            ["note"] = RemediationNote,
        };
    }
}
