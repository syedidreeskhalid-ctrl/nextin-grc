namespace NextinGrc;

/// <summary>The login of one SAP user: the username and the PBKDF2 hash of the password.</summary>
public sealed record Credential(string UserId, string Username, string PasswordHash);

/// <summary>A pending one-time login code. Only its SHA-256 hash is stored.</summary>
public sealed record LoginChallenge(string UserId, string OtpHash, DateTime CreatedAt, DateTime ExpiresAt, int Attempts);
