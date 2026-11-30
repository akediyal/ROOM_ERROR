using System;
using System.Collections.Generic;
using System.Linq;

namespace RoomError.Logic
{
    public sealed class FitAward
    {
        public bool Tight, Perfect, TransformFit;
        public int Points;
        public readonly List<string> Labels = new List<string>();
    }

    public static class RoomfitScoring
    {
        public const int PlacePoints = 50;
        public const int TightPoints = 100;
        public const int PerfectPoints = 250;
        public const int TransformPoints = 200;
        public const int CompletePoints = 1000;
        public const int SpaceBonusMax = 500;
        public const float TightThreshold = 0.6f;

        public static FitAward Evaluate(Board board, Placement p, int ignoreId)
        {
            var a = new FitAward { Points = PlacePoints };
            float contact = board.ContactRatio(p, ignoreId);
            if (contact >= 0.999f)
            {
                a.Perfect = true; a.Points += PerfectPoints; a.Labels.Add("PERFECT FIT +" + PerfectPoints);
            }
            else if (contact >= TightThreshold)
            {
                a.Tight = true; a.Points += TightPoints; a.Labels.Add("TIGHT FIT +" + TightPoints);
            }
            if (p.State != 0 && contact >= TightThreshold)
            {
                a.TransformFit = true; a.Points += TransformPoints; a.Labels.Add("TRANSFORM FIT +" + TransformPoints);
            }
            if (a.Labels.Count == 0) a.Labels.Add("PLACED +" + PlacePoints);
            return a;
        }

        public static string Rating(int score, int pieceCount)
        {
            float par = CompletePoints + 400 + pieceCount * (PlacePoints + TightPoints);
            float r = score / par;
            if (r >= 1.3f) return "S — SPATIALLY PERFECT";
            if (r >= 1.1f) return "A — EXEMPLARY";
            if (r >= 0.9f) return "B — EFFICIENT";
            return "C — ACCEPTABLE";
        }
    }

    public sealed class LevelDef
    {
        public string Id;
        public string Name;
        public string Brief;
        public string[] Map; // row 0 = far edge (max Y). '.' free, '#' fixture
        public FurnitureKind[] Pieces;
        public Dictionary<FurnitureKind, int> Required = new Dictionary<FurnitureKind, int>();

        public int Width => Map[0].Length;
        public int Depth => Map.Length;

        public IEnumerable<Cell> Blocked()
        {
            for (int row = 0; row < Map.Length; row++)
                for (int x = 0; x < Map[row].Length; x++)
                    if (Map[row][x] == '#') yield return new Cell(x, Map.Length - 1 - row);
        }

        public Board CreateBoard() => new Board(Width, Depth, Blocked());

        public int PieceArea(bool requiredStates)
        {
            int a = 0;
            foreach (var k in Pieces)
            {
                var def = FurnitureCatalog.Get(k);
                int s = requiredStates && Required.TryGetValue(k, out var rs) ? rs : 0;
                a += def.States[s].Area;
            }
            return a;
        }

        public IEnumerable<string> RequirementTexts()
        {
            foreach (var kv in Required)
            {
                var def = FurnitureCatalog.Get(kv.Key);
                yield return $"{def.Name} MUST FINISH {def.States[kv.Value].Name}";
            }
        }
    }

    public enum RoomfitEventType { Added, Removed, Changed }

    public struct RoomfitEvent
    {
        public RoomfitEventType Type;
        public PlacedPiece Piece;
        public int Id;
    }

    public struct ActionResult
    {
        public bool Ok;
        public string Reason;
        public FitAward Award;
        public PlacedPiece Piece;
    }

    public sealed class RoomfitSummary
    {
        public float SpaceUsed;
        public int TightFits, PerfectFits, TransformFits, Score, PiecesPlaced;
        public string Rating;
    }

    /// <summary>The rules of one ROOMFIT puzzle, independent of AR and rendering.</summary>
    public sealed class RoomfitSession
    {
        public readonly LevelDef Level;
        public Board Board { get; private set; }
        public event Action<RoomfitEvent> Changed;

        bool[] trayUsed;
        readonly Stack<Action> undo = new Stack<Action>();
        public int Undos { get; private set; }

        public RoomfitSession(LevelDef level) { Level = level; Restart(); }

        public void Restart()
        {
            if (Board != null)
                foreach (var p in Board.Pieces.ToList()) { Board.Remove(p.Id); Raise(RoomfitEventType.Removed, null, p.Id); }
            Board = Level.CreateBoard();
            trayUsed = new bool[Level.Pieces.Length];
            undo.Clear();
            Undos = 0;
        }

        public bool IsTrayUsed(int i) => trayUsed[i];
        public int RemainingCount => trayUsed.Count(u => !u);
        public IEnumerable<int> RemainingTray() { for (int i = 0; i < trayUsed.Length; i++) if (!trayUsed[i]) yield return i; }
        public bool AllPlaced => RemainingCount == 0;
        public bool CanUndo => undo.Count > 0;

        public IEnumerable<string> UnmetRequirements()
        {
            foreach (var kv in Level.Required)
            {
                bool ok = Board.Pieces.Any(p => p.Placement.Kind == kv.Key && p.Placement.State == kv.Value);
                if (!ok)
                {
                    var def = FurnitureCatalog.Get(kv.Key);
                    yield return $"{def.Name}: MUST BE {def.States[kv.Value].Name}";
                }
            }
        }

        public bool IsComplete => AllPlaced && !UnmetRequirements().Any();

        public int Score
        {
            get
            {
                int s = Board.Pieces.Sum(p => p.Award.Points);
                if (IsComplete) s += RoomfitScoring.CompletePoints + (int)Math.Round(SpaceUsed * RoomfitScoring.SpaceBonusMax);
                return s;
            }
        }

        public float SpaceUsed
        {
            get { int free = Board.FreeCellCount; return free == 0 ? 0 : (float)Board.OccupiedCellCount / free; }
        }

        public static string Describe(PlaceFail f)
        {
            switch (f)
            {
                case PlaceFail.OutOfBounds: return "OUTSIDE CANVAS";
                case PlaceFail.Blocked: return "FIXTURE IN THE WAY";
                case PlaceFail.Overlap: return "COLLISION";
                default: return "";
            }
        }

        public ActionResult TryPlace(int trayIndex, int state, int rotation, Cell origin)
        {
            if (trayIndex < 0 || trayIndex >= trayUsed.Length || trayUsed[trayIndex])
                return new ActionResult { Reason = "NOTHING SELECTED" };
            var p = new Placement(Level.Pieces[trayIndex], state, rotation, origin);
            var fail = Board.Check(p);
            if (fail != PlaceFail.None) return new ActionResult { Reason = Describe(fail) };

            var award = RoomfitScoring.Evaluate(Board, p, 0);
            var piece = Board.Add(p, trayIndex);
            piece.Award = award;
            trayUsed[trayIndex] = true;
            Raise(RoomfitEventType.Added, piece, piece.Id);
            int id = piece.Id;
            undo.Push(() => RemoveInternal(id));
            return new ActionResult { Ok = true, Award = award, Piece = piece };
        }

        /// <summary>Transform a piece that is already on the canvas, in place.</summary>
        public ActionResult TryTransform(int pieceId)
        {
            var piece = Board.Get(pieceId);
            if (piece == null) return new ActionResult { Reason = "NOTHING SELECTED" };
            var def = piece.Placement.Def;
            if (!def.Transformable) return new ActionResult { Reason = "NOT TRANSFORMABLE" };
            var before = piece.Placement;
            var after = before; after.State = def.NextState(before.State);
            var fail = Board.Check(after, pieceId);
            if (fail != PlaceFail.None) return new ActionResult { Reason = "NO CLEARANCE: " + Describe(fail) };

            var prevAward = piece.Award;
            Board.TryUpdate(pieceId, after);
            piece.Award = RoomfitScoring.Evaluate(Board, after, pieceId);
            Raise(RoomfitEventType.Changed, piece, pieceId);
            undo.Push(() =>
            {
                var current = Board.Get(pieceId);
                if (current == null || !Board.TryUpdate(pieceId, before)) return;
                current.Award = prevAward;
                Raise(RoomfitEventType.Changed, current, pieceId);
            });
            return new ActionResult { Ok = true, Award = piece.Award, Piece = piece };
        }

        /// <summary>Return a placed piece to the tray.</summary>
        public bool PickUp(int pieceId)
        {
            var piece = Board.Get(pieceId);
            if (piece == null) return false;
            var placement = piece.Placement;
            var award = piece.Award;
            int tray = piece.TrayIndex;
            RemoveInternal(pieceId);
            undo.Push(() =>
            {
                var re = Board.Add(placement, tray, pieceId);
                re.Award = award;
                trayUsed[tray] = true;
                Raise(RoomfitEventType.Added, re, re.Id);
            });
            return true;
        }

        public bool Undo()
        {
            if (undo.Count == 0) return false;
            undo.Pop()();
            Undos++;
            return true;
        }

        void RemoveInternal(int id)
        {
            var piece = Board.Get(id);
            if (piece == null) return;
            trayUsed[piece.TrayIndex] = false;
            Board.Remove(id);
            Raise(RoomfitEventType.Removed, piece, id);
        }

        void Raise(RoomfitEventType t, PlacedPiece p, int id) => Changed?.Invoke(new RoomfitEvent { Type = t, Piece = p, Id = id });

        public RoomfitSummary Summary()
        {
            var pieces = Board.Pieces.ToList();
            int score = Score;
            return new RoomfitSummary
            {
                SpaceUsed = SpaceUsed,
                TightFits = pieces.Count(p => p.Award.Tight),
                PerfectFits = pieces.Count(p => p.Award.Perfect),
                TransformFits = pieces.Count(p => p.Award.TransformFit),
                PiecesPlaced = pieces.Count,
                Score = score,
                Rating = RoomfitScoring.Rating(score, Level.Pieces.Length),
            };
        }
    }
}
