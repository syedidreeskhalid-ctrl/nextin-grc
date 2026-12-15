namespace NextinGrc;

/// <summary>
/// Facade: the web API, the terminal demo and the tests talk only to this class.
/// It coordinates the repositories and engines so no SQL or algorithm code leaks out.
/// </summary>
public sealed class GrcService
{
    public GrcService(Database db, IEmailSender? sender = null, TimeProvider? clock = null)
    {
        Db = db;
        Users = new UserRepository(db);
        Roles = new RoleRepository(db);
        TCodes = new TCodeRepository(db);
        Rules = new SoDRuleRepository(db);
        RiskRepo = new RiskRepository(db);
        Audit = new AuditRepository(db);
        Graph = new GraphEngine(Users, Roles, TCodes);
        Risk = new RiskEngine(Graph, Rules, RiskRepo);
        var mail = sender ?? new ConsoleEmailSender();
        var time = clock ?? TimeProvider.System;
        Verification = new VerificationService(new VerificationRepository(db), Users, mail, time);
        Auth = new AuthService(new AuthRepository(db), Users, Verification, mail, time);
    }

    public Database Db { get; }
    public UserRepository Users { get; }
    public RoleRepository Roles { get; }
    public TCodeRepository TCodes { get; }
    public SoDRuleRepository Rules { get; }
    public RiskRepository RiskRepo { get; }
    public AuditRepository Audit { get; }
    public GraphEngine Graph { get; }
    public RiskEngine Risk { get; }
    public VerificationService Verification { get; }
    public AuthService Auth { get; }

    // ── setup ────────────────────────────────────────────────────────
    /// <summary>Opens (or creates) the database, loads sample data if it is empty, and runs a scan.</summary>
    public static GrcService Bootstrap(string path, bool reset = false,
                                       IEmailSender? sender = null, TimeProvider? clock = null)
    {
        var db = new Database(path);
        db.InitSchema();
        if (reset)
        {
            foreach (var table in new[] { "sessions", "login_challenges", "credentials", "email_verifications", "audit_log", "remediation_actions", "sod_violations",
                                          "risk_assessments", "user_roles", "role_tcodes", "sod_rules",
                                          "tcodes", "roles", "auth_objects", "users", "departments" })
                db.Execute($"DELETE FROM {table}");
        }
        if (db.IsEmpty())
            SeedData.Seed(db);

        var service = new GrcService(db, sender, clock);
        service.Risk.RunFullScan();
        return service;
    }

    // ── queries used by the API ──────────────────────────────────────
    public Row Stats()
    {
        var levels = Users.GetAll()
            .Select(u => Risk.CalculateRiskScore(u.UserId).Level)
            .ToList();
        return new Row
        {
            ["total_users"] = levels.Count,
            ["high_risk"] = levels.Count(l => l == RiskLevel.HIGH),
            ["medium_risk"] = levels.Count(l => l == RiskLevel.MEDIUM),
            ["low_risk"] = levels.Count(l => l == RiskLevel.LOW),
            ["total_conflicts"] = Risk.DetectAllConflicts().Count,
            ["graph_nodes"] = Graph.NodeCount,
            ["graph_edges"] = Graph.EdgeCount,
            ["remediations_applied"] = RiskRepo.RemediationCount(),
        };
    }

    public List<Row> UsersWithRisk()
    {
        var rows = new List<Row>();
        foreach (var u in Users.GetAll())
        {
            var r = Risk.CalculateRiskScore(u.UserId);
            var row = u.ToDict();
            row["risk_score"] = r.Score;
            row["risk_level"] = r.Level.ToString();
            row["sod_conflict"] = r.HasConflict;
            rows.Add(row);
        }
        return rows;
    }

    public Row UserDetail(string userId)
    {
        var user = Users.GetById(userId);
        return new Row
        {
            ["id"] = user.UserId,
            ["name"] = user.Name,
            ["dept"] = user.Department,
            ["email"] = user.Email,
            ["status"] = user.Status,
            ["roles"] = user.RoleIds.ToList(),
            ["risk_analysis"] = Risk.CalculateRiskScore(userId).ToDict(),
            ["access_paths"] = Graph.FindAllPaths(userId),
            ["graph_stats"] = Graph.NodeStats(userId),
            ["risk_history"] = RiskRepo.History(userId),
            ["remediations"] = RiskRepo.Remediations(userId),
        };
    }

    public Row Conflicts()
    {
        var conflicts = Risk.DetectAllConflicts();
        int Count(Func<int, bool> match) => conflicts.Count(c => match((int)c["score"]!));
        return new Row
        {
            ["conflicts"] = conflicts,
            ["total_high"] = Count(s => s >= 61),
            ["total_medium"] = Count(s => s >= 31 && s < 61),
            ["total_low"] = Count(s => s < 31),
        };
    }

    public Row GraphForD3()
    {
        var levels = UsersWithRisk().ToDictionary(u => u.Str("id"), u => u.Str("risk_level"));
        return Graph.ExportForD3(levels);
    }

    // ── commands (write to the database) ─────────────────────────────
    public void AddUser(string userId, string name, string email, string department, IEnumerable<string> roleIds)
    {
        Users.Add(new User(userId, name, email, department, roleIds: roleIds));
        Rescan();
        Verification.Send(userId);   // new users must confirm their email
    }

    public void AssignRole(string userId, string roleId)
    {
        Users.AssignRole(userId, roleId);
        Rescan();
    }

    public void RevokeRole(string userId, string roleId)
    {
        Users.RevokeRole(userId, roleId);
        Rescan();
    }

    public Row Remediate(string userId, string? action) => Risk.ApplyRemediation(userId, action);

    private void Rescan()
    {
        Risk.Refresh();
        Risk.RunFullScan();
    }

    // ── data shaped for the HTML dashboard ───────────────────────────
    public Row DashboardPayload()
    {
        var users = new List<Row>();
        var byId = new Dictionary<string, User>();
        foreach (var u in Users.GetAll())
        {
            var r = Risk.CalculateRiskScore(u.UserId);
            byId[u.UserId] = u;
            users.Add(new Row
            {
                ["id"] = u.UserId,
                ["name"] = u.Name,
                ["dept"] = u.Department,
                ["roles"] = u.RoleIds.ToList(),
                ["tcodes"] = r.AccessibleTCodes,
                ["score"] = r.Score,
                ["risk"] = r.Level.ToString(),
            });
        }

        var sod = new List<Row>();
        foreach (var c in Risk.DetectAllConflicts())
        {
            var u = byId[c.Str("user_id")];
            sod.Add(new Row
            {
                ["user"] = u.UserId,
                ["name"] = u.Name,
                ["roles"] = string.Join(" + ", u.RoleIds),
                ["conflict"] = c["conflict"],
                ["score"] = c["score"],
                ["algo"] = c["algorithm"],
                ["action"] = RiskEngine.RecommendAction((int)c["score"]!),
            });
        }

        return new Row
        {
            ["users"] = users,
            ["sod"] = sod,
            ["graph"] = GraphForD3(),
            ["stats"] = Stats(),
        };
    }
}
