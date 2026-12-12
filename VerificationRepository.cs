using System.Globalization;

namespace NextinGrc;

/// <summary>The only code that touches the email_verifications table.</summary>
public sealed class VerificationRepository
{
    private readonly Database _db;

    public VerificationRepository(Database db)
    {
        _db = db;
    }

    private static string Iso(DateTime utc) => utc.ToString("O", CultureInfo.InvariantCulture);

    private static DateTime Parse(string iso) =>
        DateTime.Parse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();

    private static VerificationRecord Build(Row r) => new(
        r.Str("user_id"), r.Str("otp_hash"), r.Str("token_hash"),
        Parse(r.Str("created_at")), Parse(r.Str("expires_at")), r.Int("attempts"),
        r.StrOrNull("verified_at") is { } v ? Parse(v) : null);

    public VerificationRecord? FindByUser(string userId) =>
        _db.QueryOne("SELECT * FROM email_verifications WHERE user_id = ?", userId) is { } row ? Build(row) : null;

    public VerificationRecord? FindByTokenHash(string tokenHash) =>
        _db.QueryOne("SELECT * FROM email_verifications WHERE token_hash = ?", tokenHash) is { } row ? Build(row) : null;

    /// <summary>Creates or replaces the pending verification (a resend invalidates the old code and link).</summary>
    public void Save(string userId, string otpHash, string tokenHash, DateTime createdAt, DateTime expiresAt)
    {
        _db.Execute("""
            INSERT INTO email_verifications(user_id, otp_hash, token_hash, created_at, expires_at, attempts, verified_at)
            VALUES (?,?,?,?,?,0,NULL)
            ON CONFLICT(user_id) DO UPDATE SET
                otp_hash = excluded.otp_hash, token_hash = excluded.token_hash,
                created_at = excluded.created_at, expires_at = excluded.expires_at,
                attempts = 0, verified_at = NULL
            """, userId, otpHash, tokenHash, Iso(createdAt), Iso(expiresAt));
        Audit(userId, "VERIFY_SENT", "Verification code and link emailed");
    }

    public void IncrementAttempts(string userId) =>
        _db.Execute("UPDATE email_verifications SET attempts = attempts + 1 WHERE user_id = ?", userId);

    public void MarkVerified(string userId, DateTime when, string method)
    {
        _db.Execute("UPDATE email_verifications SET verified_at = ? WHERE user_id = ?", Iso(when), userId);
        Audit(userId, "VERIFIED", $"Email verified by {method}");
    }

    private void Audit(string userId, string operation, string details) =>
        _db.Execute("INSERT INTO audit_log(table_name, record_key, operation, details) VALUES (?,?,?,?)",
                    "email_verifications", userId, operation, details);
}
