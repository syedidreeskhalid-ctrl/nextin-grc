namespace NextinGrc;

public sealed class RoleRedesign : RemediationStrategy
{
    public override string Key => "role_redesign";
    public override string Label => "Role Redesign Applied";
    public override string ShortLabel => "Role Redesign";
    public override double Reduction => 0.85;
}
