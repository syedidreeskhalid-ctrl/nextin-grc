using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace NextinGrc;

/// <summary>Minimal-API REST endpoints, the login pages and the HTML dashboard. Same routes as the Python version.</summary>
public static class WebApp
{
    private static readonly JsonSerializerOptions JsOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static WebApplication Create(GrcService service)
    {
        var app = WebApplication.CreateBuilder().Build();

        // Map domain exceptions to HTTP status codes in one place.
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (NotFoundException e) { await Fail(context, 404, e); }
            catch (DuplicateException e) { await Fail(context, 409, e); }
            catch (ValidationException e) { await Fail(context, 400, e); }
            catch (AuthException e) { await Fail(context, e.Status, e); }
        });

        // Login gate: the dashboard and the API need a session cookie. Sign-in pages and the email verification stay open.
        app.Use(async (context, next) =>
        {
            string path = context.Request.Path.Value ?? string.Empty;
            bool loggedIn = service.Auth.UserForSession(context.Request.Cookies[AuthService.SessionCookie]) is not null;
            if (loggedIn || IsPublic(path))
            {
                await next(context);
                return;
            }
            if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { error = "Log in first" });
                return;
            }
            context.Response.Redirect("/login");
        });

        app.MapGet("/", () => Results.Content(RenderDashboard(service), "text/html"));

        // ── login pages and login API ───────────────────────────────
        app.MapGet("/login", () => Results.Content(AuthPages.Login, "text/html"));
        app.MapGet("/signup", () => Results.Content(AuthPages.Signup, "text/html"));

        app.MapGet("/logout", (HttpContext http) =>
        {
            service.Auth.Logout(http.Request.Cookies[AuthService.SessionCookie]);
            http.Response.Cookies.Delete(AuthService.SessionCookie);
            return Results.Redirect("/login");
        });

        app.MapPost("/api/auth/signup", (SignupRequest body) =>
        {
            service.Auth.SignUp(body.UserId ?? "", body.Username ?? "", body.Password ?? "");
            return Results.Json(new Row
            {
                ["user_id"] = body.UserId,
                ["message"] = "Login created. We emailed a code and a link; verify your email before logging in.",
            }, statusCode: 201);
        });

        app.MapPost("/api/auth/login", (LoginRequest body) =>
        {
            service.Auth.StartLogin(body.Username ?? "", body.Password ?? "");
            return Results.Json(new Row { ["message"] = "A login code was sent to your email" }, statusCode: 202);
        });

        app.MapPost("/api/auth/login/verify", (HttpContext http, LoginVerifyRequest body) =>
        {
            string token = service.Auth.FinishLogin(body.Username ?? "", body.Otp);
            http.Response.Cookies.Append(AuthService.SessionCookie, token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = http.Request.IsHttps,
                Expires = DateTimeOffset.UtcNow + AuthService.SessionLifetime,
                Path = "/",
            });
            return new Row { ["message"] = "Logged in" };
        });

        app.MapGet("/api/stats", () => service.Stats());

        app.MapGet("/api/users", () =>
        {
            var rows = service.UsersWithRisk();
            return new Row { ["users"] = rows, ["total"] = rows.Count };
        });

        app.MapPost("/api/users", (UserRequest body) =>
        {
            service.AddUser(body.Id ?? "", body.Name ?? "", body.Email ?? "", body.Dept ?? "",
                            body.Roles ?? new List<string>());
            return Results.Json(service.UserDetail(body.Id!), statusCode: 201);
        });

        app.MapGet("/api/users/{userId}", (string userId) => service.UserDetail(userId));

        app.MapPost("/api/users/{userId}/roles/{roleId}", (string userId, string roleId) =>
        {
            service.AssignRole(userId, roleId);
            return Results.Json(service.UserDetail(userId), statusCode: 201);
        });

        app.MapDelete("/api/users/{userId}/roles/{roleId}", (string userId, string roleId) =>
        {
            service.RevokeRole(userId, roleId);
            return service.UserDetail(userId);
        });

        app.MapGet("/api/roles", () => new Row
        {
            ["roles"] = service.Roles.GetAll().Select(r => r.ToDict()).ToList(),
        });

        // ── email verification: OTP and one-time link ───────────────
        app.MapGet("/api/users/{userId}/verification", (string userId) => service.Verification.Status(userId));

        app.MapPost("/api/users/{userId}/verification/send", (string userId) =>
        {
            service.Verification.Send(userId);
            return Results.Json(new Row { ["user_id"] = userId, ["message"] = "Verification email sent" },
                                statusCode: 202);
        });

        app.MapPost("/api/users/{userId}/verification/verify", (string userId, OtpRequest? body) =>
        {
            service.Verification.VerifyOtp(userId, body?.Otp);
            return new Row { ["user_id"] = userId, ["verified"] = true, ["message"] = "Email verified" };
        });

        // The link in the email: /verify?token=...   (no token = show the OTP form)
        app.MapGet("/verify", (string? token) =>
        {
            if (string.IsNullOrWhiteSpace(token))
                return Results.Content(VerifyPage.Form, "text/html");
            try
            {
                var userId = service.Verification.VerifyToken(token);
                return Results.Content(VerifyPage.Message("Email verified", $"User {userId} is now verified. You can log in.", true),
                                       "text/html");
            }
            catch (GrcException e)
            {
                return Results.Content(VerifyPage.Message("Verification failed", e.Message, false),
                                       "text/html", System.Text.Encoding.UTF8, 400);
            }
        });

        app.MapGet("/api/sod-conflicts", () => service.Conflicts());

        app.MapGet("/api/risk/{userId}", (string userId) => service.Risk.CalculateRiskScore(userId).ToDict());

        app.MapGet("/api/graph", () => service.GraphForD3());

        app.MapPost("/api/remediate/{userId}", (string userId, RemediateRequest? body) =>
        {
            var action = body?.Action ?? "monitor";
            return new Row
            {
                ["user_id"] = userId,
                ["action"] = action,
                ["result"] = service.Remediate(userId, action),
                ["message"] = $"Remediation \"{action}\" applied to {userId}",
            };
        });

        app.MapGet("/api/audit-log", () => new Row { ["log"] = service.Audit.Recent(50) });

        app.MapPost("/api/scan", () =>
        {
            service.Risk.Refresh();
            return service.Risk.RunFullScan();
        });

        return app;
    }

    /// <summary>Pages and endpoints that work without a session: sign-in, sign-up, logout and email verification.</summary>
    private static bool IsPublic(string path) =>
        path is "/login" or "/signup" or "/logout" or "/verify"
        || path.StartsWith("/api/auth/", StringComparison.OrdinalIgnoreCase)
        || (path.StartsWith("/api/users/", StringComparison.OrdinalIgnoreCase)
            && path.Contains("/verification", StringComparison.OrdinalIgnoreCase));

    private static Task Fail(HttpContext context, int status, Exception error)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new { error = error.Message });
    }

    /// <summary>Injects the live data into the dashboard template, as the Python version did.</summary>
    private static string RenderDashboard(GrcService service)
    {
        var payload = service.DashboardPayload();
        return EmbeddedResources.ReadText("dashboard.html")
            .Replace("__USERS__", ToJs(payload["users"]))
            .Replace("__SOD__", ToJs(payload["sod"]))
            .Replace("__GRAPH__", ToJs(payload["graph"]))
            .Replace("__STATS__", ToJs(payload["stats"]));
    }

    /// <summary>JSON that is safe inside a &lt;script&gt; block.</summary>
    private static string ToJs(object? data) =>
        JsonSerializer.Serialize(data, JsOptions).Replace("</", "<\\/");
}
