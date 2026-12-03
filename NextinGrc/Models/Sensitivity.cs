namespace NextinGrc;

/// <summary>Sensitivity of a transaction code or role. The value is the edge weight used by the graph algorithms.</summary>
public enum Sensitivity
{
    LOW = 1,
    MEDIUM = 4,
    HIGH = 7,
    CRITICAL = 10,
}

public static class SensitivityParser
{
    public static Sensitivity Parse(string? text)
    {
        var upper = (text ?? string.Empty).ToUpperInvariant();
        if (Enum.GetNames<Sensitivity>().Contains(upper))
            return Enum.Parse<Sensitivity>(upper);
        throw new ValidationException($"Invalid sensitivity: '{text}'");
    }
}
