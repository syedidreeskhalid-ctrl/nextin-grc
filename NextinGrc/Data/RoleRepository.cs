namespace NextinGrc;

public sealed class RoleRepository : BaseRepository<Role>
{
    public RoleRepository(Database db) : base(db) { }

    private Role Build(Row row)
    {
        var tcodes = Db.Query("SELECT tcode FROM role_tcodes WHERE role_id = ? ORDER BY tcode", row.Str("role_id"))
                       .Select(t => t.Str("tcode"));
        return new Role(row.Str("role_id"), row.Str("name"), SensitivityParser.Parse(row.Str("sensitivity")), tcodes);
    }

    public override List<Role> GetAll() =>
        Db.Query("SELECT * FROM roles ORDER BY role_id").Select(Build).ToList();

    public override Role GetById(string key)
    {
        var row = Db.QueryOne("SELECT * FROM roles WHERE role_id = ?", key)
                  ?? throw new NotFoundException($"Role {key} not found");
        return Build(row);
    }
}
