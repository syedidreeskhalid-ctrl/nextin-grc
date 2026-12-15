using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NextinGrc;

/// <summary>
/// Username and password login.
/// Sign-up gives an existing SAP user a username and password, and the email must then be verified with the
/// existing code or link. Logging in is two steps: the password is checked and a 6-digit code is emailed through
/// the same SMTP sender, and only the correct code opens a session. Only hashes are stored.
/// </summary>
public sealed class AuthService
{
    public const int MinPasswordLength = 8;
    public const int MaxAttempts = 5;
    public const string SessionCookie = "nextin_session";
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);

    private const string BadLogin = "Invalid username or password";
    private static readonly Regex UsernamePattern = new(@"^[A-Za-z0-9._-]{3,32}$");

    // Checked when the username is unknown, so a wrong username takes as long as a wrong password.
    private static readonly string DummyHash = PasswordHasher.Hash("not-a-real-password");

    private readonly AuthRepository _repo;
    private readonly UserRepository _users;
    private readonly VerificationService _verification;
    private readonly IEmailSender _sender;
    private readonly TimeProvider _clock;

    public AuthService(AuthRepository repo, UserRepository users, VerificationService verification,
                       IEmailSender sender, TimeProvider clock)
    {
        _repo = repo;
        _users = users;
        _verification = verification;
        _sender = sender;
        _clock = clock;
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    // ── step 0: sign-up ─────────────────────────────────────────────
    /// <summary>Gives an existing SAP user a login and emails the verification code and link.</summary>
    public void SignUp(string userId, string username, string password)
    {
        _users.GetById(userId);   // the SAP user must already exist
        if (!UsernamePattern.IsMatch(username))
            throw new ValidationException("Username must be 3-32 characters: letters, digits, '.', '_' or '-'");
        if (password.Length < MinPasswordLength)
            throw new ValidationException($"Password must be at least {MinPasswordLength} characters");
        if (_repo.FindByUser(userId) is not null)
            throw new DuplicateException($"{userId} already has a login");
        if (_repo.FindByUsername(username) is not null)
            throw new DuplicateException($"Username '{username}' is taken");

        _repo.SaveCredential(userId, username, PasswordHasher.Hash(password), Now);
        _verification.Send(userId);
    }

    // ── step 1: password, then a code by email ──────────────────────
    public void StartLogin(string username, string password)
    {
        var cred = _repo.FindByUsername(username);
        bool passwordOk = PasswordHasher.Verify(password, cred?.PasswordHash ?? DummyHash);
        if (cred is null || !passwordOk)
            throw new AuthException(401, BadLogin);

        var user = _users.GetById(cred.UserId);
        if (user.Status != "ACTIVE")
            throw new AuthException(401, BadLogin);
        if (!_verification.IsVerified(user.UserId))
            throw new AuthException(403, "Verify your email before logging in. Use the code or link we sent you.");

        var pending = _repo.FindChallenge(user.UserId);
        if (pending is not null && Now - pending.CreatedAt < VerificationService.ResendCooldown)
            throw new ValidationException(
                $"Please wait {VerificationService.ResendCooldown.TotalSeconds:0} seconds before requesting a new code");

        string code = RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();
        _repo.SaveChallenge(user.UserId, HashCode(user.UserId, code), Now, Now + CodeLifetime);

        _sender.Send(new EmailMessage(user.Email, "Nextin GRC: your login code", $"""
            Hello {user.Name},

            Your login code is: {code}

            The code expires in {CodeLifetime.TotalMinutes:0} minutes.
            If you did not try to log in, ignore this email.
            """));
    }

    // ── step 2: the code opens a session ────────────────────────────
    /// <summary>Checks the emailed code and returns a new session token for the cookie.</summary>
    public string FinishLogin(string username, string? code)
    {
        var cred = _repo.FindByUsername(username)
                   ?? throw new AuthException(401, "Incorrect code or the login has expired");
        var challenge = _repo.FindChallenge(cred.UserId)
                        ?? throw new AuthException(401, "No login code was requested. Log in again.");

        if (Now > challenge.ExpiresAt)
        {
            _repo.DeleteChallenge(cred.UserId);
            throw new AuthException(401, "The code has expired. Log in again.");
        }
        if (challenge.Attempts >= MaxAttempts)
            throw new AuthException(401, "Too many wrong attempts. Log in again.");

        if (!SameHash(challenge.OtpHash, HashCode(cred.UserId, (code ?? string.Empty).Trim())))
        {
            _repo.IncrementChallengeAttempts(cred.UserId);
            int left = MaxAttempts - challenge.Attempts - 1;
            throw new AuthException(401, $"Incorrect code. {left} attempt(s) left.");
        }

        _repo.DeleteChallenge(cred.UserId);
        return IssueSession(cred.UserId);
    }

    // ── sessions ────────────────────────────────────────────────────
    /// <summary>Creates a session for a user. Called after a correct login code (and by tests).</summary>
    public string IssueSession(string userId)
    {
        string token = NewToken();
        _repo.SaveSession(Sha256(token), userId, Now, Now + SessionLifetime);
        return token;
    }

    /// <summary>The user id behind a session cookie, or null when the cookie is missing, unknown or expired.</summary>
    public string? UserForSession(string? token) =>
        string.IsNullOrEmpty(token) ? null : _repo.FindSessionUser(Sha256(token), Now);

    public void Logout(string? token)
    {
        if (!string.IsNullOrEmpty(token))
            _repo.DeleteSession(Sha256(token));
    }

    // ── helpers ─────────────────────────────────────────────────────
    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
               .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static string Sha256(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string HashCode(string userId, string code) => Sha256($"login:{userId}:{code}");

    private static bool SameHash(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
