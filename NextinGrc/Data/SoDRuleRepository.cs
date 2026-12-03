namespace NextinGrc;

public sealed class SoDRuleRepository : BaseRepository<SoDRule>
{
    public SoDRuleRepository(Database db) : base(db) { }

    private static SoDRule Build(Row row) => new(
        row.Int("rule_id"), row.Str("tcode_a"), row.Str("tcode_b"),
        row.Str("risk_type"), row.StrOrNull("description") ?? string.Empty);

    public override List<SoDRule> GetAll() =>
        Db.Query("SELECT * FROM sod_rules ORDER BY rule_id").Select(Build).ToList();

    public override SoDRule GetById(string key)
    {
        var row = int.TryParse(key, out var id)
            ? Db.QueryOne("SELECT * FROM sod_rules WHERE rule_id = ?", id)
            : null;
        return Build(row ?? throw new NotFoundException($"SoD rule {key} not found"));
    }

    public void Add(string tcodeA, string tcodeB, string riskType, string description = "") =>
        Db.Execute("INSERT INTO sod_rules(tcode_a, tcode_b, risk_type, description) VALUES (?,?,?,?)",
                   tcodeA, tcodeB, riskType, description);
}
