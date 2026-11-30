using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RoomError.Logic;
using RoomError.Tests;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "gen") return Generator.Run(args.Skip(1).ToArray());
        int failed = 0, passed = 0;
        foreach (var m in typeof(LogicChecks).GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (m.GetParameters().Length != 0) continue;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { m.Invoke(null, null); passed++; Console.WriteLine($"PASS {m.Name} ({sw.ElapsedMilliseconds} ms)"); }
            catch (TargetInvocationException e) { failed++; Console.WriteLine($"FAIL {m.Name}: {e.InnerException?.Message}"); }
        }
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}

/// <summary>Authoring aid: finds fixture layouts that make a piece list fit exactly (with forced states).</summary>
static class Generator
{
    public static int Run(string[] a)
    {
        // gen W H fixtures slack seed tries  piece[:state] ...
        int w = int.Parse(a[0]), h = int.Parse(a[1]), fixtures = int.Parse(a[2]), slack = int.Parse(a[3]), seed = int.Parse(a[4]), tries = int.Parse(a[5]);
        var pieces = new List<FurnitureKind>(); var forced = new Dictionary<FurnitureKind, int>(); var required = new Dictionary<FurnitureKind, int>();
        foreach (var tok in a.Skip(6))
        {
            var parts = tok.Split(':');
            var k = (FurnitureKind)Enum.Parse(typeof(FurnitureKind), parts[0]);
            pieces.Add(k);
            if (parts.Length > 1) { forced[k] = int.Parse(parts[1].TrimEnd('!')); if (parts[1].EndsWith("!")) required[k] = forced[k]; }
        }
        var rng = new Random(seed);
        int found = 0;
        for (int t = 0; t < tries && found < 3; t++)
        {
            var map = Enumerable.Range(0, h).Select(_ => new char[w]).ToArray();
            foreach (var row in map) for (int x = 0; x < w; x++) row[x] = '.';
            int placed = 0;
            while (placed < fixtures)
            {
                int x = rng.Next(w), y = rng.Next(h);
                if (map[y][x] == '#') continue;
                map[y][x] = '#'; placed++;
            }
            var level = new LevelDef { Id = "gen", Map = map.Select(r => new string(r)).ToArray(), Pieces = pieces.ToArray(), Required = new Dictionary<FurnitureKind, int>(forced) };
            int free = level.Map.Sum(r => r.Count(c => c == '.'));
            if (free - level.PieceArea(true) != slack) { Console.WriteLine($"area mismatch: free {free} pieces {level.PieceArea(true)}"); return 1; }
            var r1 = Solver.Solve(level, true, 3_000_000);
            if (!r1.Solved) continue;
            var real = new LevelDef { Id = "gen", Map = level.Map, Pieces = level.Pieces, Required = required };
            var noT = Solver.Solve(real, false, 30_000_000);
            var all = Solver.Solve(real, true, 30_000_000);
            if (Environment.GetEnvironmentVariable("REQUIRE_T") == "1" && (noT.Solved || noT.Exhausted)) continue;
            Console.WriteLine($"--- try {t}: solvedWithTransforms={all.Solved} nodes={all.Nodes}  solvedWithoutTransforms={noT.Solved} exhausted={noT.Exhausted} nodes={noT.Nodes}");
            foreach (var row in level.Map) Console.WriteLine("    \"" + row + "\",");
            found++;
        }
        return 0;
    }
}
