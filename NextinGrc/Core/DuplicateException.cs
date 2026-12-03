namespace NextinGrc;

/// <summary>A record with the same unique key already exists (HTTP 409).</summary>
public sealed class DuplicateException : GrcException
{
    public DuplicateException(string message) : base(message) { }
}
