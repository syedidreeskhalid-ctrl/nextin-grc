namespace NextinGrc;

/// <summary>One row of email_verifications: the pending (or completed) verification of a user's email.</summary>
public sealed record VerificationRecord(
    string UserId,
    string OtpHash,
    string TokenHash,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    int Attempts,
    DateTime? VerifiedAt)
{
    public bool IsVerified => VerifiedAt is not null;
}
