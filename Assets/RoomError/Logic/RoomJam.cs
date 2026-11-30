using System;
using System.Collections.Generic;

namespace RoomError.Logic
{
    /// <summary>Yaw-oriented box in metres (X/Z ground plane, Y up). Simplified real-room collision for ROOM JAM.</summary>
    public struct Box
    {
        public float CX, CZ;     // centre on the ground plane
        public float HalfW, HalfD;
        public float Yaw;        // radians, rotation about +Y
        public float YMin, YMax;

        public void Axes(out float ax, out float az, out float bx, out float bz)
        {
            // Unity: rotating +yaw about Y maps local +X to (cos, -sin) and local +Z to (sin, cos).
            float c = (float)Math.Cos(Yaw), s = (float)Math.Sin(Yaw);
            ax = c; az = -s; bx = s; bz = c;
        }

        public void Corners(float[] xs, float[] zs)
        {
            Axes(out var ax, out var az, out var bx, out var bz);
            int i = 0;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    xs[i] = CX + ax * HalfW * sx + bx * HalfD * sz;
                    zs[i] = CZ + az * HalfW * sx + bz * HalfD * sz;
                    i++;
                }
        }

        float Project(float nx, float nz)
        {
            Axes(out var ax, out var az, out var bx, out var bz);
            return Math.Abs(ax * nx + az * nz) * HalfW + Math.Abs(bx * nx + bz * nz) * HalfD;
        }

        /// <summary>
        /// Separating distance on the ground plane (0 if the footprints overlap). Exact for face-to-face gaps,
        /// a lower bound otherwise; good enough for "how tight is this placement".
        /// </summary>
        public static float Gap2D(in Box a, in Box b)
        {
            float best = 0;
            var axes = AxesOf(a, b);
            float dx = b.CX - a.CX, dz = b.CZ - a.CZ;
            for (int i = 0; i < 4; i++)
            {
                float nx = axes[i * 2], nz = axes[i * 2 + 1];
                float sep = Math.Abs(dx * nx + dz * nz) - a.Project(nx, nz) - b.Project(nx, nz);
                if (sep > best) best = sep;
            }
            return best;
        }

        /// <summary>Like <see cref="Gap2D"/>, also returning the separating axis oriented from a towards b.</summary>
        public static float GapAxis(in Box a, in Box b, out float nx, out float nz)
        {
            float best = float.MinValue; nx = 1; nz = 0;
            var axes = AxesOf(a, b);
            float dx = b.CX - a.CX, dz = b.CZ - a.CZ;
            for (int i = 0; i < 4; i++)
            {
                float ax = axes[i * 2], az = axes[i * 2 + 1];
                float along = dx * ax + dz * az;
                float sep = Math.Abs(along) - a.Project(ax, az) - b.Project(ax, az);
                if (sep > best) { best = sep; float sgn = along >= 0 ? 1 : -1; nx = ax * sgn; nz = az * sgn; }
            }
            return Math.Max(0, best);
        }

        public float ProjectedHalfExtent(float nx, float nz) => Project(nx, nz);

        static float[] AxesOf(in Box a, in Box b)
        {
            a.Axes(out var a1x, out var a1z, out var a2x, out var a2z);
            b.Axes(out var b1x, out var b1z, out var b2x, out var b2z);
            return new[] { a1x, a1z, a2x, a2z, b1x, b1z, b2x, b2z };
        }

        public static bool VerticalOverlap(in Box a, in Box b) => a.YMin < b.YMax && b.YMin < a.YMax;

        /// <summary>True if the boxes intersect by more than <paramref name="tolerance"/> metres.</summary>
        public static bool Overlaps(in Box a, in Box b, float tolerance = 0.005f)
        {
            if (!VerticalOverlap(a, b)) return false;
            return Penetration2D(a, b) > tolerance;
        }

        /// <summary>Minimum overlap depth across the separating axes (&lt;= 0 means separated).</summary>
        public static float Penetration2D(in Box a, in Box b)
        {
            float min = float.MaxValue;
            var axes = AxesOf(a, b);
            float dx = b.CX - a.CX, dz = b.CZ - a.CZ;
            for (int i = 0; i < 4; i++)
            {
                float nx = axes[i * 2], nz = axes[i * 2 + 1];
                float pen = a.Project(nx, nz) + b.Project(nx, nz) - Math.Abs(dx * nx + dz * nz);
                if (pen < min) min = pen;
            }
            return min;
        }
    }

    public sealed class JamPlacedInfo
    {
        public FurnitureKind Kind;
        public int State;
        public List<Box> Boxes = new List<Box>();
        public bool OnWall, Elevated;
    }

    public sealed class JamAward
    {
        public int Points;
        public bool Tight, Unusual, Transformed;
        public float Gap;
        public readonly List<string> Labels = new List<string>();
    }

    /// <summary>ROOM JAM rules: piece queue, rerolls and scoring.</summary>
    public sealed class JamSession
    {
        public const float TightGap = 0.10f;
        public const int StartRerolls = 3;
        public const int RerollEvery = 5;

        readonly Random rng;
        public readonly List<JamPlacedInfo> Placed = new List<JamPlacedInfo>();
        public FurnitureKind Current { get; private set; }
        public FurnitureKind Next { get; private set; }
        public int Rerolls { get; private set; } = StartRerolls;
        public int Score { get; private set; }
        public int TightCount, UnusualCount, TransformCount, SkippedCount;
        public float FloorArea; // m2 claimed by floor pieces

        static readonly FurnitureKind[][] tiers =
        {
            new[] { FurnitureKind.Chair, FurnitureKind.Plant, FurnitureKind.Table, FurnitureKind.Sofa, FurnitureKind.Lamp, FurnitureKind.Cabinet, FurnitureKind.WallShelf, FurnitureKind.Painting },
            new[] { FurnitureKind.Bench, FurnitureKind.TallChair, FurnitureKind.ChairLadder, FurnitureKind.RecursiveChair, FurnitureKind.WallPlant, FurnitureKind.WallClock, FurnitureKind.SuspiciousPlant },
            new[] { FurnitureKind.FusedSofa, FurnitureKind.SofaCentipede, FurnitureKind.InfiniteDrawer, FurnitureKind.MurphyBed, FurnitureKind.GiantLamp },
            new[] { FurnitureKind.WallChair },
        };

        public JamSession(int seed)
        {
            rng = new Random(seed);
            // A gentle, fixed opening so the first minute teaches the rules.
            Current = FurnitureKind.Chair;
            Next = FurnitureKind.Table;
        }

        public int Count => Placed.Count;

        /// <summary>How strange the incoming furniture is allowed to be, 0..3.</summary>
        public int Tier => Count < 3 ? 0 : Count < 7 ? 1 : Count < 12 ? 2 : 3;

        FurnitureKind Draw()
        {
            int tier = Tier;
            // Weighted: mostly the newest tier, sometimes older ones.
            int pick = tier;
            double roll = rng.NextDouble();
            if (tier > 0 && roll < 0.35) pick = rng.Next(0, tier);
            var pool = tiers[pick];
            FurnitureKind k;
            int guard = 0;
            do { k = pool[rng.Next(pool.Length)]; } while ((k == Current || k == Next) && pool.Length > 2 && ++guard < 10);
            return k;
        }

        void Advance()
        {
            Current = Next;
            Next = Draw();
        }

        public bool Reroll()
        {
            if (Rerolls <= 0) return false;
            Rerolls--; SkippedCount++;
            Advance();
            return true;
        }

        /// <param name="wallGap">Gap to the nearest real wall (metres), if known.</param>
        public JamAward Evaluate(FurnitureKind kind, int state, IList<Box> boxes, bool onWall, bool elevated, float wallGap = float.MaxValue)
        {
            var def = FurnitureCatalog.Get(kind);
            var a = new JamAward { Points = def.Value, Gap = onWall ? float.MaxValue : wallGap };
            a.Labels.Add(def.Name + " +" + def.Value);

            foreach (var other in Placed)
                foreach (var ob in other.Boxes)
                    foreach (var b in boxes)
                        if (Box.VerticalOverlap(b, ob))
                            a.Gap = Math.Min(a.Gap, Box.Gap2D(b, ob));
            if (a.Gap <= TightGap)
            {
                a.Tight = true; a.Points += 100;
                a.Labels.Add($"TIGHT PLACEMENT ({a.Gap * 100f:0.0} CM) +100");
            }
            bool unusual = (def.Mount == Mount.Floor && (onWall || elevated)) || def.Weirdness >= 3;
            if (unusual) { a.Unusual = true; a.Points += 150; a.Labels.Add("UNUSUAL PLACEMENT +150"); }
            if (state != 0) { a.Transformed = true; a.Points += 120; a.Labels.Add("TRANSFORMED +120"); }
            return a;
        }

        /// <summary>Overlap test against everything already in the room. Returns index of the blocking piece or -1.</summary>
        public int FindCollision(IList<Box> boxes, int ignoreIndex = -1)
        {
            for (int i = 0; i < Placed.Count; i++)
            {
                if (i == ignoreIndex) continue;
                foreach (var ob in Placed[i].Boxes)
                    foreach (var b in boxes)
                        if (Box.Overlaps(b, ob)) return i;
            }
            return -1;
        }

        readonly List<JamAward> awards = new List<JamAward>();
        readonly List<FurnitureKind> previousNext = new List<FurnitureKind>();

        public JamAward Commit(FurnitureKind kind, int state, List<Box> boxes, bool onWall, bool elevated, float wallGap = float.MaxValue)
        {
            var award = Evaluate(kind, state, boxes, onWall, elevated, wallGap);
            Placed.Add(new JamPlacedInfo { Kind = kind, State = state, Boxes = boxes, OnWall = onWall, Elevated = elevated });
            awards.Add(award);
            previousNext.Add(Current);
            Score += award.Points;
            if (award.Tight) TightCount++;
            if (award.Unusual) UnusualCount++;
            if (award.Transformed) TransformCount++;
            if (!onWall) foreach (var b in boxes) FloorArea += 4 * b.HalfW * b.HalfD;
            if (Placed.Count % RerollEvery == 0) Rerolls++;
            Advance();
            return award;
        }

        /// <summary>Remove the most recent placement, reverting its score. The piece becomes current again.</summary>
        public bool UndoLast()
        {
            if (Placed.Count == 0) return false;
            int i = Placed.Count - 1;
            var p = Placed[i];
            var a = awards[i];
            if (Placed.Count % RerollEvery == 0 && Rerolls > 0) Rerolls--;
            Score -= a.Points;
            if (a.Tight) TightCount--;
            if (a.Unusual) UnusualCount--;
            if (a.Transformed) TransformCount--;
            if (!p.OnWall) foreach (var b in p.Boxes) FloorArea -= 4 * b.HalfW * b.HalfD;
            Placed.RemoveAt(i); awards.RemoveAt(i);
            Next = Current;
            Current = previousNext[i];
            previousNext.RemoveAt(i);
            return true;
        }

        /// <summary>Re-score after an already placed piece changes state in place.</summary>
        public void UpdatePlaced(int index, int state, List<Box> boxes)
        {
            var p = Placed[index];
            if (p.State == 0 && state != 0) { Score += 120; TransformCount++; }
            p.State = state;
            p.Boxes = boxes;
        }

        public static string Rating(int score, int count)
        {
            if (count >= 18 || score >= 6000) return "ROOM IS FULL. ROOM WAS ALWAYS FULL.";
            if (count >= 12 || score >= 3500) return "EXEMPLARY DENSITY";
            if (count >= 7) return "COMFORTABLY CROWDED";
            if (count >= 3) return "SPARSE BUT HOPEFUL";
            return "MINIMALIST (UNINTENTIONAL)";
        }
    }
}
