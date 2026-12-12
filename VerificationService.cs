using System.Security.Cryptography;
using System.Text;

namespace NextinGrc;

/// <summary>
/// Email verification with two ways to confirm: a 6-digit OTP typed by the user, or a one-time link.
/// Only SHA-256 hashes are stored; the OTP expires, can be tried a limited number of times,
/// and resending is rate-limited.
/// </summary>
public sealed class VerificationService
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    public const string DefaultBaseUrl = "http://localhost:5000";

    private readonly VerificationRepository _repo;
    private readonly UserRepository _users;
    private readonly IEmailSender _sender;
    private readonly TimeProvider _clock;
    private readonly string _baseUrl;

    public VerificationService(VerificationRepository repo, UserRepository users, IEmailSender sender,
                               TimeProvider clock, string baseUrl = DefaultBaseUrl)
    {
        _repo = repo;
        _users = users;
        _sender = sender;
        _clock = clock;
        _baseUrl = baseUrl.TrimEnd('/');
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    // ── send ─────────────────────────────────────────────────────────
    public void Send(string userId)
    {
        var user = _users.GetById(userId);
        var existing = _repo.FindByUser(userId);
        if (existing is { IsVerified: true })
            throw new DuplicateException($"{userId} is already verified");
        if (existing is not null && Now - existing.CreatedAt < ResendCooldown)
            throw new ValidationException(
                $"Please wait {ResendCooldown.TotalSeconds:0} seconds before requesting a new code");

        string otp = RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();
        string token = NewToken();
        _repo.Save(userId, HashOtp(userId, otp), HashToken(token), Now, Now + Lifetime);

        _sender.Send(new EmailMessage(user.Email, "Nextin GRC: verify your email", $"""
            Hello {user.Name},

            Your verification code is: {otp}

            Or click this link to verify instantly:
            {_baseUrl}/verify?token={token}

            The code and link expire in {Lifetime.TotalMinutes:0} minutes.
            If you did not request this, ignore this email.
            """));
    }

    // ── verify by OTP ────────────────────────────────────────────────
    public void VerifyOtp(string userId, string? otp)
    {
        _users.GetById(userId);
        var rec = _repo.FindByUser(userId)
                  ?? throw new NotFoundException($"No verification pending for {userId}");
        if (rec.IsVerified) throw new DuplicateException($"{userId} is already verified");
        EnsureNotExpired(rec);
        if (rec.Attempts >= MaxAttempts)
            throw new ValidationException("Too many wrong attempts. Request a new code.");

        if (!SameHash(rec.OtpHash, HashOtp(userId, (otp ?? string.Empty).Trim())))
        {
            _repo.IncrementAttempts(userId);
            int left = MaxAttempts - rec.Attempts - 1;
            throw new ValidationException($"Incorrect code. {left} attempt(s) left.");
        }
        _repo.MarkVerified(userId, Now, "OTP");
    }

    // ── verify by link ───────────────────────────────────────────────
    /// <summary>Returns the user id that was verified.</summary>
    public string VerifyToken(string? token)
    {
        var rec = _repo.FindByTokenHash(HashToken(token ?? string.Empty))
                  ?? throw new NotFoundException("This verification link is invalid or has been replaced");
        if (rec.IsVerified) throw new DuplicateException($"{rec.UserId} is already verified");
        EnsureNotExpired(rec);
        _repo.MarkVerified(rec.UserId, Now, "link");
        return rec.UserId;
    }

    // ── status ───────────────────────────────────────────────────────
    public Row Status(string userId)
    {
        _users.GetById(userId);
        var rec = _repo.FindByUser(userId);
        return new Row
        {
            ["user_id"] = userId,
            ["verified"] = rec?.IsVerified ?? false,
            ["pending"] = rec is { IsVerified: false } && rec.ExpiresAt > Now,
            ["verified_at"] = rec?.VerifiedAt?.ToString("O"),
        };
    }

    public bool IsVerified(string userId) => _repo.FindByUser(userId)?.IsVerified ?? false;

    // ── helpers ──────────────────────────────────────────────────────
    private void EnsureNotExpired(VerificationRecord rec)
    {
        if (Now > rec.ExpiresAt)
            throw new ValidationException("The code has expired. Request a new one.");
    }

    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
               .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static string Sha256(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string HashOtp(string userId, string otp) => Sha256($"{userId}:{otp}");

    private static string HashToken(string token) => Sha256(token);

    private static bool SameHash(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
