using System;
using System.Collections.Generic;
using System.Linq;

namespace RoomError.Logic
{
    /// <summary>
    /// Depth-first ROOMFIT solver used to prove every authored puzzle is solvable
    /// (and that transformation puzzles actually need their transformations).
    /// Scans for the first empty cell and either covers it with a piece or spends one unit of slack leaving it empty.
    /// </summary>
    public static class Solver
    {
        public sealed class Result
        {
            public bool Solved;
            public bool Exhausted; // node budget ran out before a decision
            public long Nodes;
            public List<Placement> Solution = new List<Placement>();
        }

        struct Shape
        {
            public int State, Rotation;
            public Cell[] Offsets; // relative to the shape's first cell in scan order (min y, then min x)
            public Cell AnchorToOrigin; // origin = firstCell + AnchorToOrigin
        }

        public static Result Solve(LevelDef level, bool allowTransforms = true, long nodeBudget = 20_000_000, Random shuffle = null)
        {
            int w = level.Width, h = level.Depth;
            var solid = new bool[w * h];
            foreach (var c in level.Blocked()) solid[c.Y * w + c.X] = true;
            int free = solid.Count(s => !s);

            var kinds = level.Pieces.GroupBy(k => k).Select(g => g.Key).ToArray();
            var counts = kinds.Select(k => level.Pieces.Count(p => p == k)).ToArray();
            var shapes = kinds.Select(k => ShapesFor(k, level, allowTransforms)).ToArray();
            if (shuffle != null)
            {
                foreach (var list in shapes)
                    for (int i = list.Count - 1; i > 0; i--) { int j = shuffle.Next(i + 1); var t = list[i]; list[i] = list[j]; list[j] = t; }
                var order = Enumerable.Range(0, kinds.Length).OrderBy(_ => shuffle.Next()).ToArray();
                kinds = order.Select(i => kinds[i]).ToArray();
                counts = order.Select(i => counts[i]).ToArray();
                shapes = order.Select(i => shapes[i]).ToArray();
            }
            else
            {
                var order = Enumerable.Range(0, kinds.Length).OrderByDescending(i => shapes[i][0].Offsets.Length).ToArray();
                kinds = order.Select(i => kinds[i]).ToArray();
                counts = order.Select(i => counts[i]).ToArray();
                shapes = order.Select(i => shapes[i]).ToArray();
            }

            int minArea = int.MaxValue;
            int area = 0;
            for (int i = 0; i < kinds.Length; i++)
            {
                int a = shapes[i].Min(s => s.Offsets.Length);
                minArea = Math.Min(minArea, a);
                area += a * counts[i];
            }

            var result = new Result();
            if (area > free) return result;
            var stack = new List<Placement>();
            int remaining = level.Pieces.Length;
            int slack = free - area; // upper bound on cells left empty (bigger states consume more)

            bool Dfs(int scanFrom, int slackLeft)
            {
                if (remaining == 0) return true;
                if (++result.Nodes > nodeBudget) { result.Exhausted = true; return false; }

                int idx = scanFrom;
                while (idx < solid.Length && solid[idx]) idx++;
                if (idx >= solid.Length) return false;
                int cx = idx % w, cy = idx / w;

                for (int k = 0; k < kinds.Length; k++)
                {
                    if (counts[k] == 0) continue;
                    foreach (var sh in shapes[k])
                    {
                        int extra = sh.Offsets.Length - MinAreaOf(shapes[k]);
                        if (extra > slackLeft) continue;
                        bool fits = true;
                        foreach (var o in sh.Offsets)
                        {
                            int x = cx + o.X, y = cy + o.Y;
                            if (x < 0 || y < 0 || x >= w || y >= h || solid[y * w + x]) { fits = false; break; }
                        }
                        if (!fits) continue;
                        foreach (var o in sh.Offsets) solid[(cy + o.Y) * w + cx + o.X] = true;
                        counts[k]--; remaining--;
                        stack.Add(new Placement(kinds[k], sh.State, sh.Rotation, new Cell(cx, cy) + sh.AnchorToOrigin));
                        if (Dfs(idx + 1, slackLeft - extra)) return true;
                        stack.RemoveAt(stack.Count - 1);
                        counts[k]++; remaining++;
                        foreach (var o in sh.Offsets) solid[(cy + o.Y) * w + cx + o.X] = false;
                        if (result.Exhausted) return false;
                    }
                }

                if (slackLeft > 0)
                {
                    solid[idx] = true;
                    bool ok = Dfs(idx + 1, slackLeft - 1);
                    solid[idx] = false;
                    if (ok) return true;
                }
                return false;
            }

            result.Solved = Dfs(0, slack);
            if (result.Solved) result.Solution = new List<Placement>(stack);
            return result;
        }

        static int MinAreaOf(List<Shape> shapes)
        {
            int m = int.MaxValue;
            foreach (var s in shapes) m = Math.Min(m, s.Offsets.Length);
            return m;
        }

        static List<Shape> ShapesFor(FurnitureKind kind, LevelDef level, bool allowTransforms)
        {
            var def = FurnitureCatalog.Get(kind);
            var list = new List<Shape>();
            var seen = new HashSet<string>();
            IEnumerable<int> states;
            if (level.Required.TryGetValue(kind, out var req)) states = new[] { req };
            else if (allowTransforms) states = Enumerable.Range(0, def.States.Length);
            else states = new[] { 0 };

            foreach (int s in states)
                for (int r = 0; r < 4; r++)
                {
                    var p = new Placement(kind, s, r, new Cell(0, 0));
                    var cells = p.Cells().ToList();
                    var first = cells.OrderBy(c => c.Y).ThenBy(c => c.X).First();
                    var offs = cells.Select(c => c - first).OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();
                    string key = string.Join(";", offs.Select(o => o.ToString()));
                    if (!seen.Add(key)) continue;
                    list.Add(new Shape { State = s, Rotation = r, Offsets = offs, AnchorToOrigin = new Cell(0, 0) - first });
                }
            // Try big shapes first: they are the most constrained.
            list.Sort((a, b) => b.Offsets.Length.CompareTo(a.Offsets.Length));
            return list;
        }
    }
}
