namespace NextinGrc;

/// <summary>
/// Strategy pattern: an abstract remediation action. Each subclass says how much of the
/// risk score it removes; the engine can use any of them interchangeably (polymorphism).
/// </summary>
public abstract class RemediationStrategy
{
    public abstract string Key { get; }
    public abstract string Label { get; }
    public abstract string ShortLabel { get; }

    /// <summary>Fraction of the risk score removed by this action (0 to 1).</summary>
    public abstract double Reduction { get; }

    public int Estimate(int beforeScore) => (int)(beforeScore * (1 - Reduction));
}
