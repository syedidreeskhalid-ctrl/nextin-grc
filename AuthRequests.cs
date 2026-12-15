namespace NextinGrc;

/// <summary>Body of POST /api/auth/signup.</summary>
public sealed record SignupRequest(string? UserId, string? Username, string? Password);

/// <summary>Body of POST /api/auth/login (step 1: password).</summary>
public sealed record LoginRequest(string? Username, string? Password);

/// <summary>Body of POST /api/auth/login/verify (step 2: emailed code).</summary>
public sealed record LoginVerifyRequest(string? Username, string? Otp);
