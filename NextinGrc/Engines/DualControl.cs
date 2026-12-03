namespace NextinGrc;

public sealed class DualControl : RemediationStrategy
{
    public override string Key => "dual_control";
    public override string Label => "Dual Control Configured";
    public override string ShortLabel => "Dual Control";
    public override double Reduction => 0.50;
}
