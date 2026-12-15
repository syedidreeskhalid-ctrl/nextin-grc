using System.Text;
using NextinGrc;
using Xunit;

namespace NextinGrc.Tests;

public sealed class GrcTests : IDisposable
{
    private readonly GrcService _svc;

    // xUnit creates a new instance for every test, so each test gets a fresh in-memory database.
    public GrcTests()
    {
        _svc = GrcService.Bootstrap(":memory:");
    }

    public void Dispose() => _svc.Db.Dispose();

    [Fact]
    public void SeedCountsMatchSampleData()
    {
        Assert.Equal(12, _svc.Users.GetAll().Count);
        Assert.Equal(4, _svc.Rules.GetAll().Count);
    }

    [Fact]
    public void BfsFindsAccessOnlyWhenPathExists()
    {
        Assert.True(_svc.Graph.BfsHasPath("USR_001", "XK01"));
        Assert.False(_svc.Graph.BfsHasPath("USR_003", "XK01"));
    }

    [Fact]
    public void DfsFindsBothRoutesToCreateVendor()
    {
        Assert.Equal(2, _svc.Graph.DfsAllPaths("USR_001", "XK01").Count);
    }

    [Fact]
    public void GraphEngineMatchesSqlView()
    {
        var graph = _svc.Risk.DetectAllConflicts()
            .Select(c => (c.Str("user_id"), c.Str("conflict")))
            .ToHashSet();
        var sql = _svc.Db.Query("SELECT * FROM v_sod_conflicts")
            .Select(r => (r.Str("user_id"), $"{r.Str("tcode_a")} ∩ {r.Str("tcode_b")}"))
            .ToHashSet();
        Assert.True(graph.SetEquals(sql));
    }

    [Fact]
    public void RiskLevelsFollowScores()
    {
        Assert.Equal(RiskLevel.LOW, _svc.Risk.CalculateRiskScore("USR_003").Level);
        Assert.Equal(100, _svc.Risk.CalculateRiskScore("USR_001").Score);
    }

    [Fact]
    public void AssignRoleUpdatesRiskAndWritesAuditLog()
    {
        int before = _svc.Risk.CalculateRiskScore("USR_003").Score;
        _svc.AssignRole("USR_003", "ROLE_FI");
        Assert.True(_svc.Risk.CalculateRiskScore("USR_003").Score > before);
        Assert.Equal("ASSIGN", _svc.Audit.Recent(1)[0].Str("operation"));
    }

    [Fact]
    public void DuplicateAndMissingRecordsAreRejected()
    {
        Assert.Throws<DuplicateException>(() => _svc.AssignRole("USR_001", "ROLE_FI"));
        Assert.Throws<NotFoundException>(() => _svc.Users.GetById("NOPE"));
    }

    [Fact]
    public void InvalidEmailIsRejected()
    {
        Assert.Throws<ValidationException>(() => new User("U1", "X", "bad-email", "IT"));
    }

    [Fact]
    public void RemediationIsStored()
    {
        var result = _svc.Remediate("USR_001", "role_redesign");
        Assert.Equal(15, (int)result["estimated_after_score"]!);
        Assert.Equal(1, _svc.RiskRepo.RemediationCount());
    }

    [Fact]
    public void ForeignKeysAreEnforced()
    {
        Assert.ThrowsAny<Exception>(() =>
            _svc.Db.Execute("INSERT INTO user_roles(user_id, role_id) VALUES ('X','Y')"));
    }

    [Fact]
    public async Task ApiEndpointsAndDashboardWork()
    {
        const string url = "http://127.0.0.1:5077";
        var app = WebApp.Create(_svc);
        app.Urls.Add(url);
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            // the dashboard and API need a logged-in session
            string session = _svc.Auth.IssueSession("USR_001");
            http.DefaultRequestHeaders.Add("Cookie", AuthService.SessionCookie + "=" + session);

            Assert.Contains("\"total_users\":12", await http.GetStringAsync("/api/stats"));

            var notFound = await http.GetAsync("/api/users/NOPE");
            Assert.Equal(404, (int)notFound.StatusCode);

            var remediate = await http.PostAsync("/api/remediate/USR_001",
                new StringContent("{\"action\":\"dual_control\"}", Encoding.UTF8, "application/json"));
            Assert.Equal(200, (int)remediate.StatusCode);

            var page = await http.GetStringAsync("/");
            Assert.Contains("\"USR_001\"", page);
            Assert.DoesNotContain("__USERS__", page);

            // without a session the API refuses and the dashboard sends the user to the login page
            using var anon = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(url) };
            var anonApi = await anon.GetAsync("/api/stats");
            Assert.Equal(401, (int)anonApi.StatusCode);
            var anonPage = await anon.GetAsync("/");
            Assert.Equal(302, (int)anonPage.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
