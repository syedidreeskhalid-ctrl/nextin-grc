namespace NextinGrc;

/// <summary>Invalid data was supplied to a model or service (HTTP 400).</summary>
public sealed class ValidationException : GrcException
{
    public ValidationException(string message) : base(message) { }
}
