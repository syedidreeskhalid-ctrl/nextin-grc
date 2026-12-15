using System.Text.RegularExpressions;
using NextinGrc;
using Xunit;

namespace NextinGrc.Tests;

public sealed class AuthTests : IDisposable
{
    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan span) => _now += span;
    }

    private sealed class CapturingSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = new();
        public void Send(EmailMessage message) => Sent.Add(message);
        /// <summary>The 6-digit code in the most recent email (verification or login).</summary>
        public string Code => Regex.Match(Sent[^1].Body, @"code is: (\d{6})").Groups[1].Value;
    }

    private readonly TestClock _clock = new();
    private readonly CapturingSender _mail = new();
    private readonly GrcService _svc;

    public AuthTests()
    {
        _svc = GrcService.Bootstrap(":memory:", sender: _mail, clock: _clock);
    }

    public void Dispose() => _svc.Db.Dispose();

    /// <summary>Signs up and completes the email verification, so the account can log in.</summary>
    private void SignUpAndVerify(string userId, string username, string password)
    {
        _svc.Auth.SignUp(userId, username, password);
        _svc.Verification.VerifyOtp(userId, _mail.Code);
    }

    [Fact]
    public void LoginIsRefusedUntilTheEmailIsVerified()
    {
        _svc.Auth.SignUp("USR_001", "ahmed.raza", "correct-horse");
        var ex = Assert.Throws<AuthException>(() => _svc.Auth.StartLogin("ahmed.raza", "correct-horse"));
        Assert.Equal(403, ex.Status);
    }

    [Fact]
    public void PasswordThenEmailedCodeOpensASession()
    {
        SignUpAndVerify("USR_001", "ahmed.raza", "correct-horse");

        _svc.Auth.StartLogin("ahmed.raza", "correct-horse");
        Assert.Contains("login code", _mail.Sent[^1].Subject.ToLowerInvariant());

        string token = _svc.Auth.FinishLogin("ahmed.raza", _mail.Code);
        Assert.Equal("USR_001", _svc.Auth.UserForSession(token));
    }

    [Fact]
    public void WrongPasswordAndUnknownUserAreRejectedWithoutSendingCode()
    {
        SignUpAndVerify("USR_001", "ahmed.raza", "correct-horse");
        int sentBefore = _mail.Sent.Count;

        var wrongPassword = Assert.Throws<AuthException>(() => _svc.Auth.StartLogin("ahmed.raza", "wrong-pass"));
        var unknownUser = Assert.Throws<AuthException>(() => _svc.Auth.StartLogin("nobody", "correct-horse"));

        Assert.Equal(401, wrongPassword.Status);
        Assert.Equal(401, unknownUser.Status);
        Assert.Equal(wrongPassword.Message, unknownUser.Message);   // same message: no username guessing
        Assert.Equal(sentBefore, _mail.Sent.Count);
    }

    [Fact]
    public void WrongCodeLocksAfterFiveTries()
    {
        SignUpAndVerify("USR_001", "ahmed.raza", "correct-horse");
        _svc.Auth.StartLogin("ahmed.raza", "correct-horse");
        string code = _mail.Code;
        string wrong = code == "000000" ? "111111" : "000000";

        for (int i = 0; i < AuthService.MaxAttempts; i++)
            Assert.Throws<AuthException>(() => _svc.Auth.FinishLogin("ahmed.raza", wrong));

        // even the right code is refused now
        Assert.Throws<AuthException>(() => _svc.Auth.FinishLogin("ahmed.raza", code));
    }

    [Fact]
    public void ExpiredCodeIsRejected()
    {
        SignUpAndVerify("USR_001", "ahmed.raza", "correct-horse");
        _svc.Auth.StartLogin("ahmed.raza", "correct-horse");
        string code = _mail.Code;
        _clock.Advance(AuthService.CodeLifetime + TimeSpan.FromSeconds(1));
        Assert.Throws<AuthException>(() => _svc.Auth.FinishLogin("ahmed.raza", code));
    }

    [Fact]
    public void LogoutEndsTheSession()
    {
        SignUpAndVerify("USR_001", "ahmed.raza", "correct-horse");
        _svc.Auth.StartLogin("ahmed.raza", "correct-horse");
        string token = _svc.Auth.FinishLogin("ahmed.raza", _mail.Code);

        _svc.Auth.Logout(token);
        Assert.Null(_svc.Auth.UserForSession(token));
    }

    [Fact]
    public void SessionExpiresAfterItsLifetime()
    {
        string token = _svc.Auth.IssueSession("USR_001");
        Assert.Equal("USR_001", _svc.Auth.UserForSession(token));
        _clock.Advance(AuthService.SessionLifetime + TimeSpan.FromSeconds(1));
        Assert.Null(_svc.Auth.UserForSession(token));
    }

    [Fact]
    public void PasswordIsStoredAsAHashNotAsText()
    {
        _svc.Auth.SignUp("USR_002", "sara.malik", "plain-secret-99");
        var row = _svc.Db.QueryOne("SELECT password_hash FROM credentials WHERE user_id = 'USR_002'")!;
        Assert.StartsWith("pbkdf2-sha256$", row.Str("password_hash"));
        Assert.DoesNotContain("plain-secret-99", row.Str("password_hash"));
    }

    [Fact]
    public void UsernamesAreUniqueIgnoringCaseAndPasswordsMustBeLongEnough()
    {
        _svc.Auth.SignUp("USR_001", "ahmed.raza", "long-enough");
        Assert.Throws<DuplicateException>(() => _svc.Auth.SignUp("USR_002", "Ahmed.Raza", "long-enough"));
        Assert.Throws<ValidationException>(() => _svc.Auth.SignUp("USR_003", "hina", "short"));
        Assert.Throws<ValidationException>(() => _svc.Auth.SignUp("USR_003", "bad name!", "long-enough"));
    }

    [Fact]
    public void EachUserCanHaveOnlyOneLogin()
    {
        _svc.Auth.SignUp("USR_001", "ahmed.raza", "long-enough");
        Assert.Throws<DuplicateException>(() => _svc.Auth.SignUp("USR_001", "ahmed2", "long-enough"));
    }
}
