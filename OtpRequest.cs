namespace NextinGrc;

/// <summary>Body of POST /api/users/{id}/verification/verify.</summary>
public sealed record OtpRequest(string? Otp);
