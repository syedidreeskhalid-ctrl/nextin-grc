namespace NextinGrc;

/// <summary>
/// Abstract base class (abstraction) for every database-backed object.
/// Every subclass must provide a unique key and a dictionary form (polymorphism).
/// </summary>
public abstract class Entity
{
    public abstract string Key { get; }

    public abstract Row ToDict();

    public override bool Equals(object? obj) =>
        obj is Entity other && GetType() == other.GetType() && Key == other.Key;

    public override int GetHashCode() => HashCode.Combine(GetType().Name, Key);

    public override string ToString() => $"{GetType().Name}('{Key}')";
}
