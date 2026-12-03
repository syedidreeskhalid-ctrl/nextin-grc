namespace NextinGrc;

/// <summary>A requested record does not exist (HTTP 404).</summary>
public sealed class NotFoundException : GrcException
{
    public NotFoundException(string message) : base(message) { }
}
