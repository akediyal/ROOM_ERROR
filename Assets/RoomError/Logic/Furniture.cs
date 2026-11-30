using System;
using System.Collections.Generic;

namespace RoomError.Logic
{
    public enum FurnitureKind
    {
        Chair, Sofa, Table, Cabinet, Lamp, Plant,
        Bench, FusedSofa, TallChair, GiantLamp,
        ChairLadder, MurphyBed, SofaCentipede, InfiniteDrawer, RecursiveChair, SuspiciousPlant,
        WallShelf, Painting, WallPlant, WallClock, WallChair,
    }

    public enum Mount { Floor, Wall }

    /// <summary>
    /// One physical configuration of a piece. Cells are in the piece's local frame:
    /// X = right, Y = forward (the side the furniture faces). For wall pieces Y = away from the wall.
    /// Height is in units. 1 unit = 1 ROOMFIT cell = <see cref="FurnitureCatalog.LifeSizeMetresPerUnit"/> in the real room.
    /// </summary>
    public sealed class FurnitureState
    {
        public readonly string Name;
        public readonly Cell[] Cells;
        public readonly float Height;
        public readonly int MinX, MinY, MaxX, MaxY;

        public FurnitureState(string name, float height, params Cell[] cells)
        {
            Name = name; Height = height; Cells = cells;
            MinX = MinY = int.MaxValue; MaxX = MaxY = int.MinValue;
            foreach (var c in cells)
            {
                MinX = Math.Min(MinX, c.X); MinY = Math.Min(MinY, c.Y);
                MaxX = Math.Max(MaxX, c.X); MaxY = Math.Max(MaxY, c.Y);
            }
        }

        public int Area => Cells.Length;
        public int Width => MaxX - MinX + 1;
        public int Depth => MaxY - MinY + 1;

        public static Cell[] Rect(int x0, int y0, int w, int d)
        {
            var list = new Cell[w * d];
            int i = 0;
            for (int y = y0; y < y0 + d; y++)
                for (int x = x0; x < x0 + w; x++)
                    list[i++] = new Cell(x, y);
            return list;
        }

        public static Cell[] Union(params Cell[][] parts)
        {
            var set = new HashSet<Cell>();
            var list = new List<Cell>();
            foreach (var p in parts)
                foreach (var c in p)
                    if (set.Add(c)) list.Add(c);
            return list.ToArray();
        }

        /// <summary>Axis-aligned rectangles (local cell space, min corner + size) covering this footprint, for real-room collision.</summary>
        public List<(int x, int y, int w, int d)> Rects()
        {
            // Greedy row-merge decomposition: good enough for the small, mostly rectangular footprints here.
            var remaining = new HashSet<Cell>(Cells);
            var rects = new List<(int, int, int, int)>();
            for (int y = MinY; y <= MaxY; y++)
                for (int x = MinX; x <= MaxX; x++)
                {
                    if (!remaining.Contains(new Cell(x, y))) continue;
                    int w = 1;
                    while (remaining.Contains(new Cell(x + w, y))) w++;
                    int d = 1;
                    while (true)
                    {
                        bool row = true;
                        for (int i = 0; i < w; i++) if (!remaining.Contains(new Cell(x + i, y + d))) { row = false; break; }
                        if (!row) break;
                        d++;
                    }
                    for (int yy = y; yy < y + d; yy++)
                        for (int xx = x; xx < x + w; xx++)
                            remaining.Remove(new Cell(xx, yy));
                    rects.Add((x, y, w, d));
                }
            return rects;
        }
    }

    public sealed class FurnitureDef
    {
        public FurnitureKind Kind;
        public string Name;
        public string Code;
        public string Tagline;
        public Mount Mount;
        /// <summary>Wall pieces: height of the piece's base above the floor, in units.</summary>
        public float MountHeight;
        public FurnitureState[] States;
        /// <summary>Verb shown on the transform button for moving from state i to the next one.</summary>
        public string[] TransformVerbs;
        public int Value;
        /// <summary>0 = catalogue-normal, 3 = should not exist.</summary>
        public int Weirdness;

        public bool Transformable => States.Length > 1;
        public FurnitureState Base => States[0];

        /// <summary>The cell that sits on the cursor. Shared by all states so transformations happen in place.</summary>
        public Cell Pivot => new Cell(Base.MinX + (Base.Width - 1) / 2, Base.MinY + (Base.Depth - 1) / 2);

        public int NextState(int state) => (state + 1) % States.Length;
        public string VerbFor(int state) => TransformVerbs != null && state < TransformVerbs.Length ? TransformVerbs[state] : "TRANSFORM";
    }

    public static class FurnitureCatalog
    {
        /// <summary>Real-room scale used by ROOM JAM and ANOMALY. A 2x2-unit chair is 50 cm square.</summary>
        public const float LifeSizeMetresPerUnit = 0.25f;

        static readonly Dictionary<FurnitureKind, FurnitureDef> defs = Build();

        public static FurnitureDef Get(FurnitureKind kind) => defs[kind];
        public static IEnumerable<FurnitureDef> All => defs.Values;

        static FurnitureState S(string name, float h, params Cell[][] rects) => new FurnitureState(name, h, FurnitureState.Union(rects));
        static Cell[] R(int x, int y, int w, int d) => FurnitureState.Rect(x, y, w, d);

        static Dictionary<FurnitureKind, FurnitureDef> Build()
        {
            var d = new Dictionary<FurnitureKind, FurnitureDef>();
            void Add(FurnitureKind k, string name, string code, string tag, int value, int weird, FurnitureState[] states,
                     string[] verbs = null, Mount mount = Mount.Floor, float mountHeight = 0)
            {
                d[k] = new FurnitureDef
                {
                    Kind = k, Name = name, Code = code, Tagline = tag, Value = value, Weirdness = weird,
                    States = states, TransformVerbs = verbs, Mount = mount, MountHeight = mountHeight,
                };
            }

            Add(FurnitureKind.Chair, "CHAIR, STACKING", "RE-CHR-0042", "Seats one (1) person.", 100, 0,
                new[] { S("STANDARD", 3.4f, R(0, 0, 2, 2)) });
            Add(FurnitureKind.Sofa, "SOFA, 3-SEAT 'CONSENSUS'", "RE-SOF-0310", "Comfortable for meetings that never end.", 250, 0,
                new[] { S("STANDARD", 3.2f, R(0, 0, 4, 2)) });
            Add(FurnitureKind.Table, "TABLE, MEETING", "RE-TBL-0117", "Gather around. Agree.", 150, 0,
                new[] { S("STANDARD", 3.0f, R(0, 0, 3, 2)) });
            Add(FurnitureKind.Cabinet, "CABINET, LOW", "RE-CAB-0204", "Holds what you put in it. Probably.", 120, 0,
                new[] { S("STANDARD", 3.2f, R(0, 0, 2, 1)) });
            Add(FurnitureKind.Lamp, "LAMP, FLOOR 'BEACON'", "RE-LMP-0009", "Provides light. Requires no outlet.", 80, 0,
                new[] { S("STANDARD", 6.4f, R(0, 0, 1, 1)) });
            Add(FurnitureKind.Plant, "PLANT, OFFICE", "RE-PLT-0001", "Low maintenance. Very low.", 60, 0,
                new[] { S("STANDARD", 3.4f, R(0, 0, 1, 1)) });

            Add(FurnitureKind.Bench, "TABLE, CONFERENCE (SINGLE-FILE)", "RE-TBL-0500", "For meetings held in a line.", 180, 1,
                new[] { S("STANDARD", 3.0f, R(0, 0, 5, 1)) });
            Add(FurnitureKind.FusedSofa, "SOFA, CONJOINED", "RE-SOF-0311", "Two sofas. One decision.", 400, 2,
                new[] { S("STANDARD", 3.2f, R(0, 0, 4, 2), R(0, 2, 2, 2)) });
            Add(FurnitureKind.TallChair, "CHAIR, EXECUTIVE (EXTENDED)", "RE-CHR-0099", "Back support for the whole building.", 200, 1,
                new[] { S("STANDARD", 11f, R(0, 0, 2, 2)) });
            Add(FurnitureKind.GiantLamp, "LAMP, FLOOR (OVERSIZED)", "RE-LMP-9000", "Illuminates adjacent rooms.", 300, 2,
                new[] { S("STANDARD", 15f, R(0, 0, 2, 2)) });

            Add(FurnitureKind.ChairLadder, "CHAIRLADDER", "RE-CHL-0230", "Sit. Climb. Repeat.", 220, 1,
                new[] { S("CHAIR", 3.4f, R(0, 0, 2, 2)), S("LADDER", 7f, R(0, 0, 1, 3)) },
                new[] { "UNFOLD LADDER", "FOLD TO CHAIR" });
            Add(FurnitureKind.MurphyBed, "BED, MURPHY 'SURPRISE'", "RE-BED-0700", "Disappears into the wall. Mostly.", 500, 2,
                new[] { S("STOWED", 8f, R(0, 0, 4, 1)), S("DEPLOYED", 8f, R(0, 0, 4, 7)) },
                new[] { "DEPLOY BED", "STOW BED" });
            Add(FurnitureKind.SofaCentipede, "SOFA, MODULAR 'CENTIPEDE'", "RE-SOF-0777", "Extends to accommodate everyone. Everyone.", 350, 2,
                new[] { S("SHORT", 3.2f, R(0, 0, 3, 2)), S("LONG", 2.8f, R(0, 0, 7, 1)) },
                new[] { "EXTEND", "RETRACT" });
            Add(FurnitureKind.InfiniteDrawer, "CABINET, STORAGE 'INFINITE'", "RE-CAB-∞", "One drawer. Sufficient.", 300, 2,
                new[] { S("CLOSED", 3.6f, R(0, 0, 3, 1)), S("OPEN", 3.6f, R(0, 0, 3, 1), R(1, 1, 1, 6)) },
                new[] { "OPEN DRAWER", "CLOSE DRAWER" });
            Add(FurnitureKind.RecursiveChair, "CHAIR, RECURSIVE", "RE-CHR-0042-0042", "Contains its own smaller selves.", 260, 1,
                new[] { S("PACKED", 4.6f, R(0, 0, 2, 2)), S("UNPACKED", 3.4f, R(0, 0, 4, 1)) },
                new[] { "UNPACK", "REPACK" });
            Add(FurnitureKind.SuspiciousPlant, "PLANT, SUSPICIOUS", "RE-PLT-0013", "Do not water after midnight.", 150, 1,
                new[] { S("DORMANT", 3.4f, R(0, 0, 1, 1)), S("FLOURISHING", 8f, R(0, 0, 2, 2)) },
                new[] { "WATER", "PRUNE" });

            Add(FurnitureKind.WallShelf, "SHELF, FLOATING", "RE-SHF-0120", "Holds three (3) decorative objects.", 120, 0,
                new[] { S("STANDARD", 1.2f, R(0, 0, 3, 1)) }, mount: Mount.Wall, mountHeight: 5f);
            Add(FurnitureKind.Painting, "ARTWORK, CORPORATE (ABSTRACT)", "RE-ART-0003", "Inspires. Quietly.", 100, 0,
                new[] { S("STANDARD", 2.4f, R(0, 0, 3, 1)) }, mount: Mount.Wall, mountHeight: 5.2f);
            Add(FurnitureKind.WallPlant, "PLANT, VERTICAL", "RE-PLT-0110", "A plant that has given up on the floor.", 110, 1,
                new[] { S("STANDARD", 3f, R(0, 0, 2, 1)) }, mount: Mount.Wall, mountHeight: 4.5f);
            Add(FurnitureKind.WallClock, "CLOCK, WALL (13-HOUR)", "RE-CLK-0013", "Gives you one extra hour.", 90, 1,
                new[] { S("STANDARD", 2f, R(0, 0, 2, 1)) }, mount: Mount.Wall, mountHeight: 7f);
            Add(FurnitureKind.WallChair, "CHAIR, WALL-MOUNTED (EXPERIMENTAL)", "RE-CHR-W042", "Saves floor space. Not for sitting.", 350, 3,
                new[] { S("STANDARD", 3.4f, R(0, 0, 2, 2)) }, mount: Mount.Wall, mountHeight: 3f);
            return d;
        }
    }
}
