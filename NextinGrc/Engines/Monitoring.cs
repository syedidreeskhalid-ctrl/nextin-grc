namespace NextinGrc;

public sealed class Monitoring : RemediationStrategy
{
    public override string Key => "monitor";
    public override string Label => "Monitoring Rules Activated";
    public override string ShortLabel => "Monitoring";
    public override double Reduction => 0.20;
}
