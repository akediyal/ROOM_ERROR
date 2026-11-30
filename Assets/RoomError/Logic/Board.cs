using System;
using System.Collections.Generic;

namespace RoomError.Logic
{
    /// <summary>A piece configuration on the ROOMFIT grid.</summary>
    public struct Placement
    {
        public FurnitureKind Kind;
        public int State;
        public int Rotation; // 0..3, counter-clockwise quarter turns seen from above
        public Cell Origin;  // board cell under the piece's pivot

        public Placement(FurnitureKind kind, int state, int rotation, Cell origin)
        {
            Kind = kind; State = state; Rotation = ((rotation % 4) + 4) % 4; Origin = origin;
        }

        public FurnitureDef Def => FurnitureCatalog.Get(Kind);

        public IEnumerable<Cell> Cells()
        {
            var def = Def;
            var pivot = def.Pivot;
            foreach (var c in def.States[State].Cells)
                yield return Origin + (c - pivot).Rotate(Rotation);
        }

        public void FillCells(List<Cell> into)
        {
            into.Clear();
            foreach (var c in Cells()) into.Add(c);
        }
    }

    public enum PlaceFail { None, OutOfBounds, Blocked, Overlap }

    public sealed class PlacedPiece
    {
        public int Id;
        public int TrayIndex;
        public Placement Placement;
        public FitAward Award;
    }

    /// <summary>ROOMFIT occupancy grid. This is the simplified collision geometry for the puzzle.</summary>
    public sealed class Board
    {
        public readonly int Width, Depth;
        readonly bool[] blocked;
        readonly int[] occupant;
        readonly Dictionary<int, PlacedPiece> pieces = new Dictionary<int, PlacedPiece>();
        readonly List<Cell> scratch = new List<Cell>(32);
        int nextId = 1;

        public Board(int width, int depth, IEnumerable<Cell> blockedCells = null)
        {
            Width = width; Depth = depth;
            blocked = new bool[width * depth];
            occupant = new int[width * depth];
            if (blockedCells != null)
                foreach (var c in blockedCells)
                    if (InBounds(c)) blocked[Index(c)] = true;
        }

        public IEnumerable<PlacedPiece> Pieces => pieces.Values;
        public int PieceCount => pieces.Count;
        public PlacedPiece Get(int id) => pieces.TryGetValue(id, out var p) ? p : null;

        int Index(Cell c) => c.Y * Width + c.X;
        public bool InBounds(Cell c) => c.X >= 0 && c.Y >= 0 && c.X < Width && c.Y < Depth;
        public bool IsBlocked(Cell c) => InBounds(c) && blocked[Index(c)];
        public int OccupantAt(Cell c) => InBounds(c) ? occupant[Index(c)] : 0;

        /// <summary>True if the cell cannot take furniture: off-board, a fixture, or another piece (other than <paramref name="ignoreId"/>).</summary>
        public bool IsSolid(Cell c, int ignoreId = 0)
        {
            if (!InBounds(c)) return true;
            int i = Index(c);
            if (blocked[i]) return true;
            return occupant[i] != 0 && occupant[i] != ignoreId;
        }

        public int FreeCellCount
        {
            get { int n = 0; for (int i = 0; i < blocked.Length; i++) if (!blocked[i]) n++; return n; }
        }

        public int OccupiedCellCount
        {
            get { int n = 0; for (int i = 0; i < occupant.Length; i++) if (occupant[i] != 0) n++; return n; }
        }

        public PlaceFail Check(Placement p, int ignoreId = 0)
        {
            var result = PlaceFail.None;
            foreach (var c in p.Cells())
            {
                if (!InBounds(c)) return PlaceFail.OutOfBounds;
                int i = Index(c);
                if (blocked[i]) result = PlaceFail.Blocked;
                else if (occupant[i] != 0 && occupant[i] != ignoreId && result == PlaceFail.None) result = PlaceFail.Overlap;
            }
            return result;
        }

        public PlacedPiece Add(Placement p, int trayIndex, int forcedId = 0)
        {
            if (Check(p) != PlaceFail.None) throw new InvalidOperationException("Invalid placement " + p.Kind);
            int id = forcedId > 0 ? forcedId : nextId++;
            if (pieces.ContainsKey(id)) throw new InvalidOperationException("Duplicate piece id " + id);
            var piece = new PlacedPiece { Id = id, TrayIndex = trayIndex, Placement = p };
            pieces[piece.Id] = piece;
            Stamp(piece.Id, p);
            return piece;
        }

        public void Remove(int id)
        {
            if (!pieces.TryGetValue(id, out var piece)) return;
            Unstamp(id);
            pieces.Remove(id);
        }

        /// <summary>Move/transform an existing piece. Returns false (and changes nothing) if the new configuration does not fit.</summary>
        public bool TryUpdate(int id, Placement p)
        {
            if (!pieces.TryGetValue(id, out var piece)) return false;
            if (Check(p, id) != PlaceFail.None) return false;
            Unstamp(id);
            piece.Placement = p;
            Stamp(id, p);
            return true;
        }

        void Stamp(int id, Placement p)
        {
            p.FillCells(scratch);
            foreach (var c in scratch) occupant[Index(c)] = id;
        }

        void Unstamp(int id)
        {
            for (int i = 0; i < occupant.Length; i++) if (occupant[i] == id) occupant[i] = 0;
        }

        /// <summary>
        /// Fraction of the footprint's perimeter edges that touch a wall of the canvas, a fixture or another piece.
        /// 1.0 = the piece is completely enclosed.
        /// </summary>
        public float ContactRatio(Placement p, int ignoreId = 0)
        {
            p.FillCells(scratch);
            var own = new HashSet<Cell>(scratch);
            int perimeter = 0, contact = 0;
            foreach (var c in own)
                foreach (var n in Cell.Neighbours4)
                {
                    var nb = c + n;
                    if (own.Contains(nb)) continue;
                    perimeter++;
                    if (IsSolid(nb, ignoreId)) contact++;
                }
            return perimeter == 0 ? 0 : (float)contact / perimeter;
        }
    }
}
