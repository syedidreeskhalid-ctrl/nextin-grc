namespace NextinGrc;

/// <summary>Abstract base class for repositories (abstraction + inheritance).</summary>
public abstract class BaseRepository<T> where T : class
{
    protected BaseRepository(Database db)
    {
        Db = db;
    }

    protected Database Db { get; }

    public abstract List<T> GetAll();

    public abstract T GetById(string key);

    public bool Exists(string key)
    {
        try
        {
            GetById(key);
            return true;
        }
        catch (NotFoundException)
        {
            return false;
        }
    }
}
