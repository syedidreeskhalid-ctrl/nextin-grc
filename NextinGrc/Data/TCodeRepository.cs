namespace NextinGrc;

public sealed class TCodeRepository : BaseRepository<TCode>
{
    public TCodeRepository(Database db) : base(db) { }

    private static TCode Build(Row row) => new(
        row.Str("tcode"), row.Str("name"), SensitivityParser.Parse(row.Str("sensitivity")), row.StrOrNull("object_id"));

    public override List<TCode> GetAll() =>
        Db.Query("SELECT * FROM tcodes ORDER BY tcode").Select(Build).ToList();

    public override TCode GetById(string key)
    {
        var row = Db.QueryOne("SELECT * FROM tcodes WHERE tcode = ?", key)
                  ?? throw new NotFoundException($"T-Code {key} not found");
        return Build(row);
    }

    public Dictionary<string, TCode> AsDictionary() => GetAll().ToDictionary(t => t.Code);
}
