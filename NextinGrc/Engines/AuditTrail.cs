namespace NextinGrc;

public sealed class AuditTrail : RemediationStrategy
{
    public override string Key => "audit_trail";
    public override string Label => "Audit Trail Enabled";
    public override string ShortLabel => "Audit Trail";
    public override double Reduction => 0.10;
}
