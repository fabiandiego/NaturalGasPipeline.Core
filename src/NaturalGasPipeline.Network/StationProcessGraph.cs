namespace NaturalGasPipeline.Network;

/// <summary>Process component identified independently of its display tag.</summary>
public sealed record ProcessUnit(int Id, string Tag, string Type);

/// <summary>Directed process pipe between two component ports.</summary>
public sealed record ProcessPipe(int Id, int FromItem, string FromPort, int ToItem, string ToPort);

/// <summary>
/// Ordered process pipes including the last pipe of each train. In a parallel layout
/// the common inlet and outlet pipes are separate from the two trains.
/// </summary>
public sealed record StationProcessGraph(IReadOnlyList<ProcessPipe> First, IReadOnlyList<ProcessPipe>? Second,
    ProcessPipe? Supply, ProcessPipe? Return)
{
    /// <summary>
    /// Trace one directed path or two paths with common lossless headers. Each process
    /// port may be used once. Reject cycles and disconnected pipes. Header branch
    /// identifiers are supplied by the catalog, which checks port existence and medium.
    /// </summary>
    public static StationProcessGraph Trace(IEnumerable<ProcessUnit> components, IEnumerable<ProcessPipe> pipes)
    {
        var items = components.ToDictionary(x => x.Id);
        var boundaries = items.Values.Where(x => x.Type == "connection-node").ToArray();
        if (boundaries.Length != 1)
            throw new ArgumentException("Place one station connection node to specify the gas train boundaries.");
        var boundary = boundaries[0];
        var outgoing = new Dictionary<(int, string), ProcessPipe>();
        var incoming = new Dictionary<(int, string), ProcessPipe>();
        var ids = new HashSet<int>();
        foreach (var pipe in pipes)
        {
            if (!ids.Add(pipe.Id) || !items.ContainsKey(pipe.FromItem) || !items.ContainsKey(pipe.ToItem))
                throw new ArgumentException($"Pipe {pipe.Id}: duplicate ID or missing endpoint.");
            if (!outgoing.TryAdd((pipe.FromItem, pipe.FromPort), pipe) ||
                !incoming.TryAdd((pipe.ToItem, pipe.ToPort), pipe))
                throw new ArgumentException($"Pipe {pipe.Id} shares a process-gas port with another pipe.");
        }

        if (!outgoing.TryGetValue((boundary.Id, "to-station"), out var supply))
            throw new ArgumentException($"Connect {boundary.Tag} to the station suction pipe.");
        var visited = new HashSet<int>();
        var start = items[supply.ToItem];
        if (start.Type != "distribution-header")
        {
            var path = Train(supply, boundary);
            if (path.Count != ids.Count) throw new ArgumentException("Disconnected process pipes outside the train.");
            return new(path, null, null, null);
        }

        var branches = outgoing.Values.Where(p => p.FromItem == start.Id)
            .OrderBy(p => p.FromPort, StringComparer.Ordinal).ToArray();
        if (branches.Length != 2 || supply.ToPort != "in")
            throw new ArgumentException($"Connect exactly two trains to distribution header {start.Tag}.");
        if (!incoming.TryGetValue((boundary.Id, "from-station"), out var tail) ||
            items[tail.FromItem].Type != "collecting-header" || tail.FromPort != "out")
            throw new ArgumentException("Connect the collecting header directly to the station return port.");
        var first = Train(branches[0], items[tail.FromItem]);
        var second = Train(branches[1], items[tail.FromItem]);
        if (first.Count + second.Count + 2 != ids.Count)
            throw new ArgumentException("Disconnected process pipes outside the parallel trains.");
        return new(first, second, supply, tail);

        List<ProcessPipe> Train(ProcessPipe step, ProcessUnit end)
        {
            var path = new List<ProcessPipe>();
            while (true)
            {
                path.Add(step);
                var target = items[step.ToItem];
                if (target == end && (end != boundary || step.ToPort == "from-station")) return path;
                if (!visited.Add(target.Id))
                    throw new ArgumentException($"The process-gas train revisits {target.Tag}.");
                string outlet = target.Type switch
                {
                    "centrifugal-compressor" or "gas-compressor-unit" when step.ToPort == "suction" => "discharge",
                    "gas-air-cooler" or "gas-cleaning-unit" or "valve" when step.ToPort == "in" => "out",
                    _ => throw new ArgumentException($"{target.Tag}: unsupported process component or inlet {step.ToPort}.")
                };
                if (!outgoing.TryGetValue((target.Id, outlet), out var next))
                    throw new ArgumentException($"Connect {target.Tag} to complete the process-gas train to {end.Tag}.");
                step = next;
            }
        }
    }
}
