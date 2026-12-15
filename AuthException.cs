namespace NextinGrc;

/// <summary>A failed login step. Status is the HTTP code: 401 for bad credentials or codes, 403 for an unverified email.</summary>
public sealed class AuthException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
