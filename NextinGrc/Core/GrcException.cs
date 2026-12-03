namespace NextinGrc;

/// <summary>Base class for every error raised by this application.</summary>
public class GrcException : Exception
{
    public GrcException(string message) : base(message) { }
}
