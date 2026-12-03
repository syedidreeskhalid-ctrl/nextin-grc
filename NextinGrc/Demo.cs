namespace NextinGrc;

/// <summary>Terminal walkthrough. Every step reads from the database.</summary>
public static class Demo
{
    public static void Run(GrcService svc)
    {
        var g = svc.Graph;
        var risk = svc.Risk;

        Header("STEP 1 — Database & graph");
        foreach (var table in new[] { "departments", "users", "roles", "tcodes", "user_roles", "role_tcodes", "sod_rules" })
        {
            int n = Convert.ToInt32(svc.Db.QueryOne($"SELECT COUNT(*) AS n FROM {table}")!["n"]);
            Console.WriteLine($"  table {table,-12} {n,3} rows");
        }
        Console.WriteLine($"  graph: {g.NodeCount} nodes, {g.EdgeCount} edges");

        Header("STEP 2 — BFS: does the user reach the t-code?");
        foreach (var (user, tcode) in new[] { ("USR_001", "XK01"), ("USR_003", "XK01"), ("USR_007", "F110"), ("USR_006", "FB03") })
            Console.WriteLine($"  {user} → {tcode}: {(g.BfsHasPath(user, tcode) ? "ACCESS" : "no access")}");

        Header("STEP 3 — DFS: all paths USR_001 → XK01");
        foreach (var path in g.DfsAllPaths("USR_001", "XK01"))
            Console.WriteLine("  " + string.Join(" → ", path));

        Header("STEP 4 — A* weighted path");
        foreach (var (user, tcode) in new[] { ("USR_001", "XK02"), ("USR_005", "SU10") })
        {
            var (path, weight) = g.AStarRiskPath(user, tcode);
            Console.WriteLine($"  {user} → {tcode}: {string.Join(" → ", path)}  [weight={weight}]");
        }

        Header("STEP 5 — Risk scores (saved to risk_assessments)");
        foreach (var u in svc.Users.GetAll())
        {
            var r = risk.CalculateRiskScore(u.UserId);
            Console.WriteLine($"  {u.UserId}  {u.Name,-14} {r.Score,3}/100  {r.Level}");
        }

        Header("STEP 6 — SoD conflicts (graph engine vs SQL view)");
        var graphPairs = risk.DetectAllConflicts()
            .Select(c => (c.Str("user_id"), c.Str("conflict")))
            .ToHashSet();
        var sqlPairs = svc.Db.Query("SELECT * FROM v_sod_conflicts")
            .Select(r => (r.Str("user_id"), $"{r.Str("tcode_a")} ∩ {r.Str("tcode_b")}"))
            .ToHashSet();
        Console.WriteLine($"  graph engine: {graphPairs.Count}   SQL view: {sqlPairs.Count}   " +
                          $"match: {graphPairs.SetEquals(sqlPairs)}");

        Header("STEP 7 — Remediation (stored in remediation_actions)");
        foreach (var key in RiskEngine.Strategies.Keys)
        {
            var r = svc.Remediate("USR_001", key);
            Console.WriteLine($"  {key,-14} {r["before_score"]} → {r["estimated_after_score"]}");
        }
        Console.WriteLine($"  rows in remediation_actions: {svc.RiskRepo.RemediationCount()}");

        Header("STEP 8 — Audit log (filled by SQL triggers)");
        svc.AssignRole("USR_003", "ROLE_AP");
        svc.RevokeRole("USR_003", "ROLE_AP");
        foreach (var row in svc.Audit.Recent(5))
            Console.WriteLine($"  {row.Str("logged_at")}  {row.Str("operation"),-10} {row.Str("record_key")}  {row.Str("details")}");
    }

    private static void Header(string title)
    {
        string bar = new('═', 8);
        Console.WriteLine($"\n{bar} {title} {bar}");
    }
}
