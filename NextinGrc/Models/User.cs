namespace NextinGrc;

/// <summary>A SAP user (USR02 row) together with the roles assigned to it.</summary>
public sealed class User : Entity
{
    private readonly List<string> _roleIds;

    public User(string userId, string name, string email, string department,
                string status = "ACTIVE", IEnumerable<string>? roleIds = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ValidationException("user_id is required");
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("name is required");
        if (!(email ?? string.Empty).Contains('@'))
            throw new ValidationException($"Invalid email: '{email}'");

        UserId = userId;
        Name = name;
        Email = email!;
        Department = department;
        Status = status;
        _roleIds = roleIds?.ToList() ?? new List<string>();
    }

    public string UserId { get; }
    public string Name { get; }
    public string Email { get; }
    public string Department { get; }
    public string Status { get; }

    /// <summary>A copy of the list, so callers cannot change the internal state (encapsulation).</summary>
    public IReadOnlyList<string> RoleIds => _roleIds.ToList();

    public override string Key => UserId;

    public override Row ToDict() => new()
    {
        ["id"] = UserId,
        ["name"] = Name,
        ["dept"] = Department,
        ["email"] = Email,
        ["status"] = Status,
        ["roles"] = RoleIds.ToList(),
    };
}
