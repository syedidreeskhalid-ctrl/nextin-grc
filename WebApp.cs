using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace NextinGrc;

/// <summary>Minimal-API REST endpoints and the HTML dashboard. Same routes as the Python version.</summary>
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
        });

        app.MapGet("/", () => Results.Content(RenderDashboard(service), "text/html"));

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
                return Results.Content(VerifyPage.Message("Email verified", $"User {userId} is now verified.", true),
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

    private static Task Fail(HttpContext context, int status, GrcException error)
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
