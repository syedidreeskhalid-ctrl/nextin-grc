namespace NextinGrc;

/// <summary>A SAP transaction code (TSTC row).</summary>
public sealed class TCode : Entity
{
    public TCode(string code, string name, Sensitivity sensitivity, string? objectId = null)
    {
        Code = code;
        Name = name;
        Sensitivity = sensitivity;
        ObjectId = objectId;
    }

    public string Code { get; }
    public string Name { get; }
    public Sensitivity Sensitivity { get; }
    public string? ObjectId { get; }

    /// <summary>Edge weight used by the graph algorithms.</summary>
    public int Weight => (int)Sensitivity;

    public override string Key => Code;

    public override Row ToDict() => new()
    {
        ["code"] = Code,
        ["name"] = Name,
        ["sensitivity"] = Sensitivity.ToString(),
        ["object"] = ObjectId,
    };
}
