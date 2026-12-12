using System.Text.RegularExpressions;
using NextinGrc;
using Xunit;

namespace NextinGrc.Tests;

public sealed class VerificationTests : IDisposable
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
        public string Otp => Regex.Match(Sent[^1].Body, @"code is: (\d{6})").Groups[1].Value;
        public string Token => Regex.Match(Sent[^1].Body, @"token=([A-Za-z0-9_-]+)").Groups[1].Value;
    }

    private readonly TestClock _clock = new();
    private readonly CapturingSender _mail = new();
    private readonly GrcService _svc;

    public VerificationTests()
    {
        _svc = GrcService.Bootstrap(":memory:", sender: _mail, clock: _clock);
    }

    public void Dispose() => _svc.Db.Dispose();

    [Fact]
    public void CorrectOtpVerifiesTheUser()
    {
        _svc.Verification.Send("USR_001");
        Assert.False(_svc.Verification.IsVerified("USR_001"));
        _svc.Verification.VerifyOtp("USR_001", _mail.Otp);
        Assert.True(_svc.Verification.IsVerified("USR_001"));
    }

    [Fact]
    public void WrongOtpIsRejectedAndLocksAfterFiveTries()
    {
        _svc.Verification.Send("USR_001");
        for (int i = 0; i < VerificationService.MaxAttempts; i++)
            Assert.Throws<ValidationException>(() => _svc.Verification.VerifyOtp("USR_001", "000000x"));
        // even the right code is refused now
        Assert.Throws<ValidationException>(() => _svc.Verification.VerifyOtp("USR_001", _mail.Otp));
    }

    [Fact]
    public void ExpiredOtpIsRejected()
    {
        _svc.Verification.Send("USR_001");
        _clock.Advance(VerificationService.Lifetime + TimeSpan.FromSeconds(1));
        Assert.Throws<ValidationException>(() => _svc.Verification.VerifyOtp("USR_001", _mail.Otp));
    }

    [Fact]
    public void VerificationLinkWorksOnce()
    {
        _svc.Verification.Send("USR_002");
        Assert.Equal("USR_002", _svc.Verification.VerifyToken(_mail.Token));
        Assert.True(_svc.Verification.IsVerified("USR_002"));
        Assert.Throws<DuplicateException>(() => _svc.Verification.VerifyToken(_mail.Token));
    }

    [Fact]
    public void ResendIsRateLimitedAndInvalidatesTheOldCode()
    {
        _svc.Verification.Send("USR_001");
        string oldOtp = _mail.Otp;
        Assert.Throws<ValidationException>(() => _svc.Verification.Send("USR_001"));

        _clock.Advance(VerificationService.ResendCooldown + TimeSpan.FromSeconds(1));
        _svc.Verification.Send("USR_001");
        Assert.Equal(2, _mail.Sent.Count);
        if (oldOtp != _mail.Otp)
            Assert.Throws<ValidationException>(() => _svc.Verification.VerifyOtp("USR_001", oldOtp));
    }

    [Fact]
    public void CodeIsNotStoredInPlainText()
    {
        _svc.Verification.Send("USR_001");
        var row = _svc.Db.QueryOne("SELECT otp_hash FROM email_verifications WHERE user_id = 'USR_001'")!;
        Assert.DoesNotContain(_mail.Otp, row.Str("otp_hash"));
    }

    [Fact]
    public void RegisteringAUserSendsAVerificationEmail()
    {
        _svc.AddUser("USR_900", "Test User", "test.user@example.com", "IT", new List<string>());
        Assert.Equal("test.user@example.com", _mail.Sent[^1].To);
        Assert.Contains("/verify?token=", _mail.Sent[^1].Body);
    }
}
