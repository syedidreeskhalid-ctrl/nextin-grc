namespace NextinGrc;

public enum RiskLevel
{
    LOW,
    MEDIUM,
    HIGH,
}

public static class RiskLevelRules
{
    public static RiskLevel FromScore(int score) =>
        score >= 61 ? RiskLevel.HIGH :
        score >= 31 ? RiskLevel.MEDIUM :
        RiskLevel.LOW;
}
