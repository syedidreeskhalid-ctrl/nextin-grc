using System.Globalization;

namespace NextinGrc;

/// <summary>The only code that touches the credentials, login_challenges and sessions tables.</summary>
public sealed class AuthRepository
{
    private readonly Database _db;

    public AuthRepository(Database db)
    {
        _db = db;
    }

    private static string Iso(DateTime utc) => utc.ToString("O", CultureInfo.InvariantCulture);

    private static DateTime Parse(string iso) =>
        DateTime.Parse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();

    private static Credential ToCredential(Row r) => new(r.Str("user_id"), r.Str("username"), r.Str("password_hash"));

    // ── credentials ─────────────────────────────────────────────────
    public Credential? FindByUser(string userId) =>
        _db.QueryOne("SELECT * FROM credentials WHERE user_id = ?", userId) is { } row ? ToCredential(row) : null;

    /// <summary>Usernames are case-insensitive (the column uses NOCASE).</summary>
    public Credential? FindByUsername(string username) =>
        _db.QueryOne("SELECT * FROM credentials WHERE username = ?", username) is { } row ? ToCredential(row) : null;

    public void SaveCredential(string userId, string username, string passwordHash, DateTime createdAt) =>
        _db.Execute("INSERT INTO credentials(user_id, username, password_hash, created_at) VALUES (?,?,?,?)",
                    userId, username, passwordHash, Iso(createdAt));

    // ── login codes ─────────────────────────────────────────────────
    public LoginChallenge? FindChallenge(string userId) =>
        _db.QueryOne("SELECT * FROM login_challenges WHERE user_id = ?", userId) is { } r
            ? new LoginChallenge(r.Str("user_id"), r.Str("otp_hash"), Parse(r.Str("created_at")),
                                 Parse(r.Str("expires_at")), r.Int("attempts"))
            : null;

    /// <summary>Creates or replaces the pending code (a new request invalidates the old one).</summary>
    public void SaveChallenge(string userId, string otpHash, DateTime createdAt, DateTime expiresAt) =>
        _db.Execute("""
            INSERT INTO login_challenges(user_id, otp_hash, created_at, expires_at, attempts)
            VALUES (?,?,?,?,0)
            ON CONFLICT(user_id) DO UPDATE SET
                otp_hash = excluded.otp_hash, created_at = excluded.created_at,
                expires_at = excluded.expires_at, attempts = 0
            """, userId, otpHash, Iso(createdAt), Iso(expiresAt));

    public void IncrementChallengeAttempts(string userId) =>
        _db.Execute("UPDATE login_challenges SET attempts = attempts + 1 WHERE user_id = ?", userId);

    public void DeleteChallenge(string userId) =>
        _db.Execute("DELETE FROM login_challenges WHERE user_id = ?", userId);

    // ── sessions (only hashes of the cookie token are stored) ──────
    public void SaveSession(string tokenHash, string userId, DateTime createdAt, DateTime expiresAt) =>
        _db.Execute("INSERT INTO sessions(token_hash, user_id, created_at, expires_at) VALUES (?,?,?,?)",
                    tokenHash, userId, Iso(createdAt), Iso(expiresAt));

    /// <summary>The user behind a session, or null when the session is unknown or expired.</summary>
    public string? FindSessionUser(string tokenHash, DateTime now) =>
        _db.QueryOne("SELECT user_id, expires_at FROM sessions WHERE token_hash = ?", tokenHash) is { } r
        && Parse(r.Str("expires_at")) > now
            ? r.Str("user_id")
            : null;

    public void DeleteSession(string tokenHash) =>
        _db.Execute("DELETE FROM sessions WHERE token_hash = ?", tokenHash);
}
