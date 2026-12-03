namespace NextinGrc;

/// <summary>Body of POST /api/users.</summary>
public sealed record UserRequest(string? Id, string? Name, string? Email, string? Dept, List<string>? Roles);
