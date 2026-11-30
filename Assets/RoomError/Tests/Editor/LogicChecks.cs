using System;
using System.Collections.Generic;
using System.Linq;
using RoomError.Logic;

namespace RoomError.Tests
{
    /// <summary>
    /// Engine-independent checks of ROOM//ERROR's rules. Each public static method is one check and throws on failure.
    /// Run inside Unity by LogicTests.cs (NUnit, EditMode) and outside Unity by the LogicTests dotnet project.
    /// </summary>
    public static class LogicChecks
    {
        static void True(bool cond, string msg) { if (!cond) throw new Exception(msg); }
        static void Eq<T>(T expected, T actual, string msg) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{msg}: expected {expected}, got {actual}"); }
        static void Near(float expected, float actual, float tol, string msg) { if (Math.Abs(expected - actual) > tol) throw new Exception($"{msg}: expected {expected}, got {actual}"); }

        // ---------------------------------------------------------------- footprints

        public static void CellRotationIsQuarterTurnCounterClockwise()
        {
            Eq(new Cell(0, 1), new Cell(1, 0).Rotate(1), "+x rotates to +y");
            Eq(new Cell(-1, 0), new Cell(0, 1).Rotate(1), "+y rotates to -x");
            Eq(new Cell(3, -2), new Cell(3, -2).Rotate(4), "four turns is identity");
            Eq(new Cell(3, -2).Rotate(-1), new Cell(3, -2).Rotate(3), "negative steps wrap");
        }

        public static void EveryStateContainsThePivotSoTransformsHappenInPlace()
        {
            foreach (var def in FurnitureCatalog.All)
                foreach (var s in def.States)
                    True(s.Cells.Contains(def.Pivot), $"{def.Kind}/{s.Name} must contain pivot {def.Pivot}");
        }

        public static void RotationPreservesFootprintAndPivot()
        {
            foreach (var def in FurnitureCatalog.All)
                for (int s = 0; s < def.States.Length; s++)
                    for (int r = 0; r < 4; r++)
                    {
                        var p = new Placement(def.Kind, s, r, new Cell(10, 10));
                        var cells = p.Cells().ToList();
                        Eq(def.States[s].Area, cells.Distinct().Count(), $"{def.Kind} area under rotation {r}");
                        True(cells.Contains(new Cell(10, 10)), $"{def.Kind} pivot stays on the cursor at rotation {r}");
                    }
        }

        public static void RectDecompositionCoversFootprintExactly()
        {
            foreach (var def in FurnitureCatalog.All)
                foreach (var s in def.States)
                {
                    var covered = new List<Cell>();
                    foreach (var (x, y, w, d) in s.Rects())
                        covered.AddRange(FurnitureState.Rect(x, y, w, d));
                    Eq(s.Area, covered.Count, $"{def.Kind}/{s.Name} rect cells");
                    True(new HashSet<Cell>(covered).SetEquals(s.Cells), $"{def.Kind}/{s.Name} rect cover matches");
                }
        }

        public static void TransformablesChangeFootprint()
        {
            foreach (var def in FurnitureCatalog.All.Where(d => d.Transformable))
            {
                var a = new HashSet<Cell>(def.States[0].Cells);
                True(!a.SetEquals(def.States[1].Cells), $"{def.Kind} states must differ in footprint");
                Eq(def.States.Length, def.TransformVerbs.Length, $"{def.Kind} has a verb per state");
            }
        }

        // ---------------------------------------------------------------- board

        public static void BoardRejectsOutOfBoundsBlockedAndOverlap()
        {
            var b = new Board(6, 4, new[] { new Cell(5, 3) });
            Eq(PlaceFail.OutOfBounds, b.Check(new Placement(FurnitureKind.Sofa, 0, 0, new Cell(4, 0))), "sofa past the right edge");
            Eq(PlaceFail.Blocked, b.Check(new Placement(FurnitureKind.Lamp, 0, 0, new Cell(5, 3))), "lamp on a fixture");
            var sofa = b.Add(new Placement(FurnitureKind.Sofa, 0, 0, new Cell(1, 0)), 0);
            Eq(PlaceFail.Overlap, b.Check(new Placement(FurnitureKind.Chair, 0, 0, new Cell(3, 1))), "chair onto sofa");
            Eq(PlaceFail.None, b.Check(new Placement(FurnitureKind.Chair, 0, 0, new Cell(4, 0))), "chair beside sofa");
            Eq(8, b.OccupiedCellCount, "sofa occupies 8 cells");
            b.Remove(sofa.Id);
            Eq(0, b.OccupiedCellCount, "removed");
        }

        public static void ContactRatioMeasuresHowEnclosedAPieceIs()
        {
            var b = new Board(4, 4);
            // Chair 2x2 in the corner: 8 perimeter edges, 4 against the canvas boundary.
            Near(0.5f, b.ContactRatio(new Placement(FurnitureKind.Chair, 0, 0, new Cell(0, 0))), 1e-4f, "corner chair");
            Near(0f, b.ContactRatio(new Placement(FurnitureKind.Lamp, 0, 0, new Cell(1, 1))), 1e-4f, "lamp in open floor");
            var full = new Board(2, 2);
            Near(1f, full.ContactRatio(new Placement(FurnitureKind.Chair, 0, 0, new Cell(0, 0))), 1e-4f, "chair filling a 2x2 canvas");
        }

        public static void ScoringAwardsTightPerfectAndTransformFits()
        {
            var b = new Board(2, 2);
            var perfect = RoomfitScoring.Evaluate(b, new Placement(FurnitureKind.Chair, 0, 0, new Cell(0, 0)), 0);
            True(perfect.Perfect && !perfect.Tight, "2x2 chair in 2x2 is perfect");
            Eq(RoomfitScoring.PlacePoints + RoomfitScoring.PerfectPoints, perfect.Points, "perfect points");

            var strip = new Board(1, 3);
            var ladder = RoomfitScoring.Evaluate(strip, new Placement(FurnitureKind.ChairLadder, 1, 0, new Cell(0, 0)), 0);
            True(ladder.Perfect && ladder.TransformFit, "ladder filling a 1x3 slot is a perfect transform fit");

            var open = new Board(10, 10);
            var loose = RoomfitScoring.Evaluate(open, new Placement(FurnitureKind.Chair, 0, 0, new Cell(5, 5)), 0);
            True(!loose.Tight && !loose.Perfect && !loose.TransformFit, "chair in the open is just placed");
            Eq(RoomfitScoring.PlacePoints, loose.Points, "plain placement points");
        }

        public static void UndoAfterPickUpRestoresTheSamePiece()
        {
            var s = new RoomfitSession(Levels.All[0]);
            var r = s.TryPlace(0, 0, 0, new Cell(1, 0));
            True(r.Ok, "place sofa");
            int id = r.Piece.Id;
            True(s.PickUp(id), "pick up");
            Eq(0, s.Board.PieceCount, "picked up");
            True(s.Undo(), "undo pick-up");
            Eq(1, s.Board.PieceCount, "piece back");
            True(s.Board.Get(id) != null, "same id after undoing pick-up");
            True(s.Undo(), "undo placement");
            Eq(0, s.Board.PieceCount, "placement undone");
            True(!s.IsTrayUsed(0), "back in the tray");
        }

        public static void TransformInPlaceRespectsClearanceAndUndo()
        {
            var level = new LevelDef { Id = "t", Map = new[] { "....", "....", "....", "...." }, Pieces = new[] { FurnitureKind.MurphyBed, FurnitureKind.Lamp } };
            var s = new RoomfitSession(level);
            // Stowed bed along the near edge; deploying needs 4x7 which does not fit in a 4x4 canvas.
            var bed = s.TryPlace(0, 0, 0, new Cell(1, 0));
            True(bed.Ok, "stowed bed fits");
            var t = s.TryTransform(bed.Piece.Id);
            True(!t.Ok && t.Reason.StartsWith("NO CLEARANCE"), "cannot deploy into a 4x4 canvas");
            Eq(0, s.Board.Get(bed.Piece.Id).Placement.State, "state unchanged on failure");

            var chair = new LevelDef { Id = "t2", Map = new[] { ".", ".", "." }, Pieces = new[] { FurnitureKind.ChairLadder } };
            var s2 = new RoomfitSession(chair);
            True(!s2.TryPlace(0, 0, 0, new Cell(0, 0)).Ok, "chair state does not fit a 1-wide slot");
            var ok = s2.TryPlace(0, 1, 0, new Cell(0, 0));
            True(ok.Ok && s2.IsComplete, "ladder state fits and completes");
            var fold = s2.TryTransform(ok.Piece.Id);
            True(!fold.Ok, "cannot fold back into a chair in a 1-wide slot");
        }

        public static void CompletionNeedsEveryPieceAndEveryRequirement()
        {
            var level = Levels.All.First(l => l.Id == "RF-04");
            var sol = Solver.Solve(level);
            True(sol.Solved, "RF-04 solvable");
            var s = new RoomfitSession(level);
            var used = new bool[level.Pieces.Length];
            foreach (var p in sol.Solution)
            {
                int tray = Enumerable.Range(0, level.Pieces.Length).First(i => !used[i] && level.Pieces[i] == p.Kind);
                used[tray] = true;
                var placedState = p.Kind == FurnitureKind.MurphyBed ? 0 : p.State; // place the bed stowed first
                if (p.Kind == FurnitureKind.MurphyBed) continue;
                True(s.TryPlace(tray, placedState, p.Rotation, p.Origin).Ok, "place " + p.Kind);
            }
            True(!s.AllPlaced && !s.IsComplete, "bed still in tray");
            var bedPlacement = sol.Solution.First(p => p.Kind == FurnitureKind.MurphyBed);
            int bedTray = Array.IndexOf(level.Pieces, FurnitureKind.MurphyBed);
            var bed = s.TryPlace(bedTray, 0, bedPlacement.Rotation, bedPlacement.Origin);
            True(bed.Ok, "stowed bed placed");
            True(s.AllPlaced && !s.IsComplete, "all placed but requirement unmet");
            True(s.UnmetRequirements().Any(), "requirement reported");
            True(s.TryTransform(bed.Piece.Id).Ok, "deploy in place");
            True(s.IsComplete, "complete once deployed");
            var summary = s.Summary();
            True(summary.Score > RoomfitScoring.CompletePoints, "completion bonus counted");
            Near(level.PieceArea(true) / (float)s.Board.FreeCellCount, summary.SpaceUsed, 1e-4f, "space used");
        }

        // ---------------------------------------------------------------- levels

        public static void ThereAreEightPuzzlesWithUniqueIds()
        {
            Eq(8, Levels.All.Length, "puzzle count");
            Eq(8, Levels.All.Select(l => l.Id).Distinct().Count(), "unique ids");
            foreach (var l in Levels.All)
                True(l.Map.All(r => r.Length == l.Width), l.Id + " rows have equal width");
        }

        public static void EveryPuzzleIsSolvable()
        {
            foreach (var l in Levels.All)
            {
                var r = Solver.Solve(l, true, 50_000_000);
                True(r.Solved, $"{l.Id} must be solvable (nodes {r.Nodes}, exhausted {r.Exhausted})");
                // Replay the solution through the real rules.
                var b = l.CreateBoard();
                foreach (var p in r.Solution) b.Add(p, 0);
                foreach (var kv in l.Required)
                    True(r.Solution.Any(p => p.Kind == kv.Key && p.State == kv.Value), l.Id + " satisfies " + kv.Key);
            }
        }

        public static void TransformPuzzlesNeedTheirTransformations()
        {
            foreach (var id in new[] { "RF-03", "RF-05", "RF-06", "RF-07" })
            {
                var l = Levels.All.First(x => x.Id == id);
                var r = Solver.Solve(l, false, 60_000_000);
                True(!r.Exhausted, id + " search finished");
                True(!r.Solved, id + " must be impossible without transformations");
            }
        }

        // ---------------------------------------------------------------- scaling

        public static void CanvasScaleIsOneUniformFactor()
        {
            var s = new CanvasScale(10, 8, 1.0f);
            Near(0.1f, s.MetresPerUnit, 1e-6f, "1 m across 10 units");
            Near(0.8f, s.PhysicalDepth, 1e-5f, "depth uses the same factor");
            var small = new CanvasScale(10, 8, 0.4f);
            float sofaBig = FurnitureCatalog.Get(FurnitureKind.Sofa).Base.Width * s.MetresPerUnit;
            float sofaSmall = FurnitureCatalog.Get(FurnitureKind.Sofa).Base.Width * small.MetresPerUnit;
            Near(0.4f, sofaBig / s.PhysicalWidth, 1e-5f, "sofa spans 40% of canvas (large)");
            Near(0.4f, sofaSmall / small.PhysicalWidth, 1e-5f, "sofa spans 40% of canvas (small)");
            var clamped = new CanvasScale(10, 8, 100f);
            Near(CanvasScale.MaxUnit, clamped.MetresPerUnit, 1e-6f, "clamped to max");
        }

        public static void CellCentreAndCellAtRoundTrip()
        {
            var s = new CanvasScale(7, 5, 0.7f);
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 7; x++)
                {
                    s.CellCentre(new Cell(x, y), out var cx, out var cz);
                    Eq(new Cell(x, y), s.CellAt(cx, cz), "round trip");
                    Eq(new Cell(x, y), s.CellAt(cx + 0.49f, cz - 0.49f), "anywhere inside the cell");
                }
        }

        // ---------------------------------------------------------------- room jam

        static Box B(float x, float z, float w, float d, float yawDeg = 0, float y0 = 0, float y1 = 1) =>
            new Box { CX = x, CZ = z, HalfW = w / 2, HalfD = d / 2, Yaw = yawDeg * (float)Math.PI / 180f, YMin = y0, YMax = y1 };

        public static void BoxesOverlapAndMeasureGaps()
        {
            True(Box.Overlaps(B(0, 0, 1, 1), B(0.5f, 0, 1, 1)), "half-overlapping squares");
            True(!Box.Overlaps(B(0, 0, 1, 1), B(1.05f, 0, 1, 1)), "5 cm apart");
            Near(0.05f, Box.Gap2D(B(0, 0, 1, 1), B(1.05f, 0, 1, 1)), 1e-4f, "gap measured");
            True(!Box.Overlaps(B(0, 0, 1, 1, 0, 0, 1), B(0, 0, 1, 1, 0, 1.2f, 2)), "stacked vertically, no overlap");
            // A 45-degree square whose corner points at a neighbour: separated even though AABBs would overlap.
            True(!Box.Overlaps(B(0, 0, 1, 1, 45), B(1.25f, 0, 1, 1)), "rotated corner clears");
            True(Box.Overlaps(B(0, 0, 1, 1, 45), B(1.0f, 0, 1, 1)), "rotated corner hits");
        }

        public static void JamQueueEscalatesAndRerollsRefill()
        {
            var j = new JamSession(1234);
            Eq(FurnitureKind.Chair, j.Current, "first piece is a chair");
            Eq(JamSession.StartRerolls, j.Rerolls, "starting rerolls");
            True(j.Reroll(), "reroll");
            Eq(JamSession.StartRerolls - 1, j.Rerolls, "one fewer reroll");
            int maxWeird = 0;
            for (int i = 0; i < 20; i++)
            {
                maxWeird = Math.Max(maxWeird, FurnitureCatalog.Get(j.Current).Weirdness);
                j.Commit(j.Current, 0, new List<Box> { B(i * 3, 0, 1, 1) }, false, false);
            }
            Eq(3, j.Tier, "tier tops out");
            True(maxWeird >= 2, "furniture got stranger");
            Eq(JamSession.StartRerolls - 1 + 20 / JamSession.RerollEvery, j.Rerolls, "earned rerolls");
            while (j.Reroll()) { }
            True(!j.Reroll(), "rerolls run out");
        }

        public static void JamScoringRewardsTightUnusualAndTransformed()
        {
            var j = new JamSession(1);
            j.Commit(FurnitureKind.Sofa, 0, new List<Box> { B(0, 0, 1, 0.5f) }, false, false);
            var tight = j.Evaluate(FurnitureKind.Chair, 0, new[] { B(0.8f, 0, 0.5f, 0.5f) }, false, false);
            True(tight.Tight, "5 cm from the sofa is tight");
            var far = j.Evaluate(FurnitureKind.Chair, 0, new[] { B(3, 0, 0.5f, 0.5f) }, false, false);
            True(!far.Tight && !far.Unusual, "far away chair is ordinary");
            var wall = j.Evaluate(FurnitureKind.Chair, 0, new[] { B(3, 0, 0.5f, 0.5f) }, true, false);
            True(wall.Unusual, "floor chair on a wall is unusual");
            var shelf = j.Evaluate(FurnitureKind.WallShelf, 0, new[] { B(3, 0, 0.5f, 0.5f) }, true, false);
            True(!shelf.Unusual, "wall shelf on a wall is normal");
            var bed = j.Evaluate(FurnitureKind.MurphyBed, 1, new[] { B(5, 0, 1, 2) }, false, false);
            True(bed.Transformed, "deployed bed counts as transformed");
            True(j.FindCollision(new[] { B(0.2f, 0, 0.5f, 0.5f) }) == 0, "collision with sofa found");
            True(j.FindCollision(new[] { B(4, 4, 0.5f, 0.5f) }) == -1, "free space");
        }

        public static void JamUndoRestoresScoreAndQueue()
        {
            var j = new JamSession(5);
            var first = j.Current; var second = j.Next;
            j.Commit(first, 0, new List<Box> { B(0, 0, 1, 1) }, false, false);
            int scoreAfter = j.Score;
            True(scoreAfter > 0 && j.Current == second, "committed");
            True(j.UndoLast(), "undo");
            Eq(0, j.Score, "score reverted");
            Eq(first, j.Current, "piece is current again");
            Eq(second, j.Next, "queue restored");
            Eq(0, j.Count, "nothing placed");
            True(!j.UndoLast(), "nothing more to undo");
        }

        public static void JamWallGapCountsAsTight()
        {
            var j = new JamSession(2);
            var a = j.Evaluate(FurnitureKind.Sofa, 0, new[] { B(0, 0, 1, 0.5f) }, false, false, 0.02f);
            True(a.Tight, "2 cm from a real wall is tight");
            var b = j.Evaluate(FurnitureKind.Sofa, 0, new[] { B(0, 0, 1, 0.5f) }, false, false, 0.5f);
            True(!b.Tight, "50 cm is not");
        }

        public static void GapAxisPointsFromAToB()
        {
            float g = Box.GapAxis(B(0, 0, 1, 1), B(0, 2, 1, 1), out var nx, out var nz);
            Near(1f, g, 1e-4f, "gap along z");
            Near(0f, nx, 1e-4f, "axis x"); Near(1f, nz, 1e-4f, "axis z towards b");
        }

        // ---------------------------------------------------------------- anomaly

        static List<AnomalyItem> Items(params FurnitureKind[] kinds) =>
            kinds.Select((k, i) => new AnomalyItem { Id = i + 1, Kind = k }).ToList();

        public static void AnomalyTypesEscalateByRound()
        {
            True(!AnomalySession.TypesForRound(1).Contains(AnomalyType.Duplicated), "round 1 is gentle");
            True(AnomalySession.TypesForRound(2).Contains(AnomalyType.Duplicated), "round 2 duplicates");
            True(AnomalySession.TypesForRound(4).Contains(AnomalyType.Approached), "round 4 approaches");
            Eq(1, AnomalySession.AnomaliesForRound(1), "one anomaly first");
            Eq(3, AnomalySession.AnomaliesForRound(6), "three at the end");
            True(AnomalySession.ObjectCountForRound(1) >= 5 && AnomalySession.ObjectCountForRound(6) > AnomalySession.ObjectCountForRound(1), "more objects later");
        }

        public static void AnomalyPlanOnlyPicksApplicableChanges()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var s = new AnomalySession(seed);
                for (int round = 1; round <= AnomalySession.RoundCount; round++)
                {
                    s.BeginRound(Items(FurnitureKind.Plant, FurnitureKind.Lamp, FurnitureKind.Chair, FurnitureKind.MurphyBed, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.InfiniteDrawer, FurnitureKind.Cabinet, FurnitureKind.SuspiciousPlant));
                    var plan = s.Plan(_ => true);
                    Eq(AnomalySession.AnomaliesForRound(round), plan.Count, "planned count");
                    Eq(plan.Count, plan.Select(c => c.TargetId).Distinct().Count(), "distinct targets");
                    foreach (var c in plan)
                    {
                        var kind = s.Items.First(i => i.Id == c.TargetId).Kind;
                        True(AnomalySession.TypesForRound(round).Contains(c.Type), "type unlocked");
                        if (c.Type == AnomalyType.Rotated) True(!AnomalySession.IsRotationallySymmetric(kind), "no invisible rotations");
                        if (c.Type == AnomalyType.Transformed) True(FurnitureCatalog.Get(kind).Transformable, "only transformables transform");
                        if (c.Type == AnomalyType.Swapped) True(c.OtherId != 0 && s.Items.First(i => i.Id == c.OtherId).Kind != kind, "swap with a different kind");
                    }
                    // finish round
                    foreach (var c in plan) c.Applied = true;
                    s.EndRound(true);
                    s.Continue();
                }
            }
        }

        public static void AnomaliesWaitUntilThePlayerLooksAway()
        {
            var s = new AnomalySession(7);
            s.BeginRound(Items(FurnitureKind.Chair, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Lamp, FurnitureKind.Plant));
            var visible = new HashSet<int> { 1, 2, 3, 4, 5 };
            Func<int, bool> isVis = id => visible.Contains(id);
            s.SkipMemorize();
            var ev = s.Tick(0.1f, isVis);
            Eq(AnomalyPhase.AwaitLookAway, s.Phase, "waiting for look-away");
            True(ev.All(e => e.Type != AnomalyEventType.Apply), "nothing changes while watched");
            var target = s.Changes[0].TargetId;
            ev = s.Tick(1f, isVis);
            True(ev.All(e => e.Type != AnomalyEventType.Apply), "still watched");
            visible.Remove(target);
            ev = s.Tick(0.1f, isVis);
            True(ev.Any(e => e.Type == AnomalyEventType.Apply && e.Change.TargetId == target), "applied once unseen");
            True(ev.Any(e => e.Type == AnomalyEventType.SearchStarted), "search starts");
            Eq(AnomalyPhase.Search, s.Phase, "searching");
        }

        public static void AnomalyBlackoutWhenThePlayerNeverLooksAway()
        {
            var s = new AnomalySession(3);
            s.BeginRound(Items(FurnitureKind.Chair, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Cabinet, FurnitureKind.Plant));
            s.SkipMemorize();
            s.Tick(0.1f, _ => true);
            var ev = s.Tick(AnomalySession.LookAwayTimeout + 0.1f, _ => true);
            True(ev.Any(e => e.Type == AnomalyEventType.Blackout && e.Changes.Count == 1), "blackout covers the change");
            Eq(AnomalyPhase.Search, s.Phase, "search after blackout");
        }

        public static void AnomalyTapsJudgeCorrectWrongAndStrikes()
        {
            var s = new AnomalySession(11);
            s.BeginRound(Items(FurnitureKind.Chair, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Cabinet, FurnitureKind.Plant));
            s.SkipMemorize();
            s.Tick(0.1f, _ => false);
            Eq(AnomalyPhase.Search, s.Phase, "search");
            int target = s.Changes[0].TargetId;
            int wrong = s.Items.First(i => i.Id != target).Id;
            var w = s.Tap(wrong);
            True(!w.Correct && s.Strikes == 1, "wrong tap is a strike");
            var c = s.Tap(target);
            True(c.Correct && c.RoundOver && s.LastRoundCleared, "correct tap clears round 1");
            True(s.Score > 0, "scored");
            True(s.Continue(), "round 2 follows");

            s.BeginRound(Items(FurnitureKind.Chair, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Cabinet, FurnitureKind.Plant, FurnitureKind.Lamp));
            s.SkipMemorize();
            s.Tick(0.1f, _ => false);
            int t2 = s.Changes[0].TargetId;
            int innocent = s.Items.First(i => i.Id != t2).Id;
            s.Tap(innocent); s.Tap(innocent);
            var last = s.Tap(innocent);
            True(last.RoundOver && !s.LastRoundCleared, "three strikes fails the round");
            Eq(1, s.MissedTotal, "missed anomaly counted");
        }

        public static void ApproachingFurnitureCreepsOnlyWhenUnobserved()
        {
            var s = new AnomalySession(5);
            for (int r = 0; r < 3; r++) { s.BeginRound(Items(FurnitureKind.Chair)); s.SkipMemorize(); s.Tick(0, _ => false); s.EndRound(true); s.Continue(); }
            s.BeginRound(Items(FurnitureKind.Chair, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Cabinet, FurnitureKind.Plant, FurnitureKind.Lamp, FurnitureKind.Bench, FurnitureKind.TallChair));
            s.SkipMemorize();
            s.Tick(0.1f, _ => true);
            foreach (var c in s.Changes) c.Type = AnomalyType.Approached;
            bool visible = false;
            s.Tick(0.1f, _ => visible); // applies, starts search
            visible = true; s.Tick(0.1f, _ => visible);
            visible = false; var ev = s.Tick(0.1f, _ => visible);
            True(ev.Count(e => e.Type == AnomalyEventType.Creep) == s.Changes.Count, "creeps once per look-away");
            ev = s.Tick(0.1f, _ => visible);
            True(ev.All(e => e.Type != AnomalyEventType.Creep), "no creep while still unobserved");
            for (int i = 0; i < 10; i++) { s.Tick(0.1f, _ => true); s.Tick(0.1f, _ => false); }
            True(s.Changes.All(c => c.Creeps == AnomalySession.MaxCreeps), "creeping is capped");
        }

        public static void AnomalySessionEndsAfterSixRounds()
        {
            var s = new AnomalySession(99);
            int rounds = 0;
            while (true)
            {
                s.BeginRound(Items(FurnitureKind.Chair, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Cabinet, FurnitureKind.Plant, FurnitureKind.Lamp));
                rounds++;
                s.SkipMemorize();
                s.Tick(0.1f, _ => false);
                foreach (var c in s.Changes.ToList()) s.Tap(c.TargetId);
                if (!s.Continue()) break;
            }
            Eq(AnomalySession.RoundCount, rounds, "rounds played");
            Eq(AnomalyPhase.Finished, s.Phase, "finished");
            True(s.Rating().Length > 0, "has a rating");
        }
    }
}
