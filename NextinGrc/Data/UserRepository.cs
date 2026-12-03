namespace NextinGrc;

public sealed class UserRepository : BaseRepository<User>
{
    private const string Select = """
        SELECT u.user_id, u.name, u.email, u.status, d.name AS dept
        FROM users u JOIN departments d ON d.dept_id = u.dept_id
        """;

    public UserRepository(Database db) : base(db) { }

    private List<string> RolesOf(string userId) =>
        Db.Query("SELECT role_id FROM user_roles WHERE user_id = ? ORDER BY role_id", userId)
          .Select(r => r.Str("role_id"))
          .ToList();

    private User Build(Row row) => new(
        row.Str("user_id"), row.Str("name"), row.Str("email"), row.Str("dept"),
        row.Str("status"), RolesOf(row.Str("user_id")));

    public override List<User> GetAll() =>
        Db.Query(Select + " ORDER BY u.user_id").Select(Build).ToList();

    public override User GetById(string key)
    {
        var row = Db.QueryOne(Select + " WHERE u.user_id = ?", key)
                  ?? throw new NotFoundException($"User {key} not found");
        return Build(row);
    }

    public void Add(User user)
    {
        if (Exists(user.UserId))
            throw new DuplicateException($"User {user.UserId} already exists");

        Db.InTransaction(tx =>
        {
            tx.Execute("INSERT OR IGNORE INTO departments(name) VALUES (?)", user.Department);
            var dept = tx.QueryOne("SELECT dept_id FROM departments WHERE name = ?", user.Department)!;
            tx.Execute("INSERT INTO users(user_id, name, email, dept_id, status) VALUES (?,?,?,?,?)",
                       user.UserId, user.Name, user.Email, dept.Int("dept_id"), user.Status);
            foreach (var roleId in user.RoleIds)
                tx.Execute("INSERT INTO user_roles(user_id, role_id) VALUES (?,?)", user.UserId, roleId);
        });
    }

    public void Delete(string userId)
    {
        GetById(userId);
        Db.Execute("DELETE FROM users WHERE user_id = ?", userId);
    }

    public void AssignRole(string userId, string roleId)
    {
        GetById(userId);
        if (Db.QueryOne("SELECT 1 FROM roles WHERE role_id = ?", roleId) is null)
            throw new NotFoundException($"Role {roleId} not found");
        if (Db.QueryOne("SELECT 1 FROM user_roles WHERE user_id = ? AND role_id = ?", userId, roleId) is not null)
            throw new DuplicateException($"{userId} already has {roleId}");
        Db.Execute("INSERT INTO user_roles(user_id, role_id) VALUES (?,?)", userId, roleId);
    }

    public void RevokeRole(string userId, string roleId)
    {
        int removed = Db.Execute("DELETE FROM user_roles WHERE user_id = ? AND role_id = ?", userId, roleId);
        if (removed == 0)
            throw new NotFoundException($"{userId} does not have {roleId}");
    }
}
