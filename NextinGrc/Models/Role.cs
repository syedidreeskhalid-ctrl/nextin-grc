namespace NextinGrc;

/// <summary>A SAP role (AGR_DEFINE row) that grants a set of transaction codes.</summary>
public sealed class Role : Entity
{
    private readonly List<string> _tcodeIds;

    public Role(string roleId, string name, Sensitivity sensitivity, IEnumerable<string>? tcodeIds = null)
    {
        RoleId = roleId;
        Name = name;
        Sensitivity = sensitivity;
        _tcodeIds = tcodeIds?.ToList() ?? new List<string>();
    }

    public string RoleId { get; }
    public string Name { get; }
    public Sensitivity Sensitivity { get; }
    public IReadOnlyList<string> TCodeIds => _tcodeIds.ToList();

    public override string Key => RoleId;

    public override Row ToDict() => new()
    {
        ["id"] = RoleId,
        ["name"] = Name,
        ["sensitivity"] = Sensitivity.ToString(),
        ["tcodes"] = TCodeIds.ToList(),
    };
}
