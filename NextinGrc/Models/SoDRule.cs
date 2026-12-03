namespace NextinGrc;

/// <summary>Two transaction codes that one person must never hold together.</summary>
public sealed class SoDRule : Entity
{
    public SoDRule(int ruleId, string tcodeA, string tcodeB, string riskType = "", string description = "")
    {
        if (tcodeA == tcodeB) throw new ValidationException("A SoD rule needs two different t-codes");
        RuleId = ruleId;
        TCodeA = tcodeA;
        TCodeB = tcodeB;
        RiskType = riskType;
        Description = description;
    }

    public int RuleId { get; }
    public string TCodeA { get; }
    public string TCodeB { get; }
    public string RiskType { get; }
    public string Description { get; }

    public string Label => $"{TCodeA} ∩ {TCodeB}";

    public override string Key => RuleId.ToString();

    public bool IsViolatedBy(ISet<string> accessible) =>
        accessible.Contains(TCodeA) && accessible.Contains(TCodeB);

    /// <summary>40 points if either t-code is CRITICAL, otherwise 25.</summary>
    public int ConflictWeight(IReadOnlyDictionary<string, TCode> tcodes)
    {
        var s1 = tcodes.GetValueOrDefault(TCodeA)?.Sensitivity ?? Sensitivity.LOW;
        var s2 = tcodes.GetValueOrDefault(TCodeB)?.Sensitivity ?? Sensitivity.LOW;
        return s1 == Sensitivity.CRITICAL || s2 == Sensitivity.CRITICAL ? 40 : 25;
    }

    public override Row ToDict() => new()
    {
        ["id"] = RuleId,
        ["tcode_a"] = TCodeA,
        ["tcode_b"] = TCodeB,
        ["risk_type"] = RiskType,
        ["description"] = Description,
    };
}
