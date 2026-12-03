namespace NextinGrc;

/// <summary>
/// Builds the USER -> ROLE -> TCODE graph from the database and runs BFS, DFS and a
/// weighted shortest-path search (A* with a zero heuristic, which is how NetworkX runs it by default).
/// The graph is kept in insertion order so results match the Python version.
/// </summary>
public sealed class GraphEngine
{
    private sealed record NodeInfo(string Type, string? Sensitivity);
    private sealed record Edge(string From, string To, int Weight, string Rel);

    private readonly UserRepository _users;
    private readonly RoleRepository _roles;
    private readonly TCodeRepository _tcodes;

    private readonly List<string> _nodeOrder = new();
    private readonly Dictionary<string, NodeInfo> _nodes = new();
    private readonly Dictionary<string, List<Edge>> _out = new();

    public GraphEngine(UserRepository users, RoleRepository roles, TCodeRepository tcodes)
    {
        _users = users;
        _roles = roles;
        _tcodes = tcodes;
        Refresh();
    }

    public IReadOnlyDictionary<string, TCode> TCodeInfo { get; private set; } = new Dictionary<string, TCode>();

    public int NodeCount => _nodeOrder.Count;
    public int EdgeCount => _out.Values.Sum(edges => edges.Count);
    public bool HasNode(string id) => _nodes.ContainsKey(id);

    // ── build ────────────────────────────────────────────────────────
    public void Refresh()
    {
        _nodeOrder.Clear();
        _nodes.Clear();
        _out.Clear();
        TCodeInfo = _tcodes.AsDictionary();

        foreach (var role in _roles.GetAll())
        {
            AddNode(role.RoleId, "role", role.Sensitivity.ToString());
            foreach (var code in role.TCodeIds)
            {
                var sens = TCodeInfo.GetValueOrDefault(code)?.Sensitivity ?? Sensitivity.LOW;
                AddNode(code, "tcode", sens.ToString());
                AddEdge(role.RoleId, code, (int)sens, "grants_access");
            }
        }

        foreach (var user in _users.GetAll())
        {
            AddNode(user.UserId, "user", null);
            foreach (var roleId in user.RoleIds)
                AddEdge(user.UserId, roleId, 1, "assigned_to");
        }
    }

    private void AddNode(string id, string type, string? sensitivity)
    {
        if (!_nodes.ContainsKey(id))
        {
            _nodeOrder.Add(id);
            _out[id] = new List<Edge>();
        }
        _nodes[id] = new NodeInfo(type, sensitivity);
    }

    private void AddEdge(string from, string to, int weight, string rel) =>
        _out[from].Add(new Edge(from, to, weight, rel));

    public List<string> NodesOfType(string type) =>
        _nodeOrder.Where(n => _nodes[n].Type == type).ToList();

    // ── algorithm 1: BFS ─────────────────────────────────────────────
    /// <summary>Does an access path exist from source to target? O(V + E).</summary>
    public bool BfsHasPath(string source, string target)
    {
        if (!HasNode(source) || !HasNode(target)) return false;

        var visited = new HashSet<string>();
        var queue = new Queue<string>();
        queue.Enqueue(source);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (node == target) return true;
            if (!visited.Add(node)) continue;
            foreach (var edge in _out[node])
                if (!visited.Contains(edge.To)) queue.Enqueue(edge.To);
        }
        return false;
    }

    /// <summary>BFS from the user; collects every reachable transaction code.</summary>
    public HashSet<string> AccessibleTCodes(string userId)
    {
        var found = new HashSet<string>();
        if (!HasNode(userId)) return found;

        var visited = new HashSet<string>();
        var queue = new Queue<string>();
        queue.Enqueue(userId);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (!visited.Add(node)) continue;
            if (_nodes[node].Type == "tcode")
            {
                found.Add(node);
                continue;
            }
            foreach (var edge in _out[node])
                if (!visited.Contains(edge.To)) queue.Enqueue(edge.To);
        }
        return found;
    }

    // ── algorithm 2: DFS ─────────────────────────────────────────────
    /// <summary>Enumerates every access path (iterative DFS, depth-limited).</summary>
    public List<List<string>> DfsAllPaths(string source, string target, int maxDepth = 5)
    {
        var paths = new List<List<string>>();
        if (!HasNode(source) || !HasNode(target)) return paths;

        var stack = new Stack<(string Node, List<string> Path)>();
        stack.Push((source, new List<string> { source }));
        while (stack.Count > 0)
        {
            var (node, path) = stack.Pop();
            if (node == target)
            {
                paths.Add(path);
                continue;
            }
            if (path.Count >= maxDepth) continue;

            foreach (var edge in _out[node])
                if (!path.Contains(edge.To))
                    stack.Push((edge.To, new List<string>(path) { edge.To }));
        }
        return paths;
    }

    // ── algorithm 3: weighted shortest path (A*) ─────────────────────
    /// <summary>
    /// Lowest-total-weight path from source to target. The weight shows how sensitive the
    /// access chain is (CRITICAL = 10, HIGH = 7, MEDIUM = 4, LOW = 1, user to role = 1).
    /// </summary>
    public (List<string> Path, int Weight) AStarRiskPath(string source, string target)
    {
        if (!HasNode(source) || !HasNode(target)) return (new List<string>(), 0);

        var dist = new Dictionary<string, int> { [source] = 0 };
        var parent = new Dictionary<string, string?> { [source] = null };
        var explored = new HashSet<string>();
        var queue = new PriorityQueue<string, (int Cost, int Seq)>();
        int seq = 0;
        queue.Enqueue(source, (0, seq++));

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == target)
            {
                var path = new List<string>();
                for (string? node = target; node is not null; node = parent[node])
                    path.Add(node);
                path.Reverse();
                return (path, dist[target]);
            }
            if (!explored.Add(current)) continue;

            foreach (var edge in _out[current])
            {
                if (explored.Contains(edge.To)) continue;
                int cost = dist[current] + edge.Weight;
                if (!dist.TryGetValue(edge.To, out var known) || cost < known)
                {
                    dist[edge.To] = cost;
                    parent[edge.To] = current;
                    queue.Enqueue(edge.To, (cost, seq++));
                }
            }
        }
        return (new List<string>(), 0);
    }

    // ── reports and export ───────────────────────────────────────────
    public List<Row> FindAllPaths(string userId)
    {
        var results = new List<Row>();
        foreach (var code in NodesOfType("tcode"))
        {
            if (!BfsHasPath(userId, code)) continue;
            var sens = TCodeInfo.GetValueOrDefault(code)?.Sensitivity.ToString() ?? "LOW";
            foreach (var path in DfsAllPaths(userId, code, maxDepth: 4))
                results.Add(new Row { ["tcode"] = code, ["path"] = path, ["sensitivity"] = sens });
        }
        return results;
    }

    public Row NodeStats(string userId)
    {
        if (!HasNode(userId)) return new Row();

        int outDegree = _out[userId].Count;
        int inDegree = _out.Values.SelectMany(edges => edges).Count(e => e.To == userId);
        return new Row
        {
            ["degree"] = inDegree + outDegree,
            ["out_degree"] = outDegree,
            ["successors"] = _out[userId].Select(e => e.To).ToList(),
        };
    }

    /// <summary>Nodes and links for the dashboard's access graph, coloured by risk.</summary>
    public Row ExportForD3(Dictionary<string, string> userLevels)
    {
        var toRisk = new Dictionary<string, string>
        {
            ["CRITICAL"] = "HIGH", ["HIGH"] = "HIGH", ["MEDIUM"] = "MEDIUM", ["LOW"] = "LOW",
        };

        var nodes = _nodeOrder.Select(id =>
        {
            var info = _nodes[id];
            string risk = info.Type == "user"
                ? userLevels.GetValueOrDefault(id, "LOW")
                : toRisk.GetValueOrDefault(info.Sensitivity ?? "LOW", "LOW");
            return new Row { ["id"] = id, ["label"] = id, ["type"] = info.Type, ["risk"] = risk };
        }).ToList();

        var links = _nodeOrder.SelectMany(id => _out[id]).Select(e => new Row
        {
            ["source"] = e.From,
            ["target"] = e.To,
            ["weight"] = e.Weight,
            ["rel"] = e.Rel,
        }).ToList();

        return new Row { ["nodes"] = nodes, ["links"] = links };
    }
}
