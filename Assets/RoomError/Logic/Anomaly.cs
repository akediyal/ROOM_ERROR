using System;
using System.Collections.Generic;
using System.Linq;

namespace RoomError.Logic
{
    public enum AnomalyType
    {
        Moved, Rotated, Vanished,
        Grew, Shrank, Duplicated,
        Transformed, UpsideDown,
        Approached, Levitated, Swapped,
    }

    public enum AnomalyPhase { Idle, Memorize, AwaitLookAway, Search, RoundResult, Finished }

    public sealed class AnomalyItem
    {
        public int Id;
        public FurnitureKind Kind;
        public bool Changed;
    }

    public sealed class AnomalyChange
    {
        public AnomalyType Type;
        public int TargetId;
        public int OtherId;     // swap partner
        public int CloneId;     // duplicate (assigned by the presentation layer)
        public bool Applied, Found;
        public int Creeps;      // Approached: times it moved closer while unobserved
        public float AppliedAt;

        public bool Involves(int id) => id == TargetId || (id != 0 && (id == OtherId || id == CloneId));
    }

    public enum AnomalyEventType { Apply, Blackout, Creep, SearchStarted, RoundCleared, RoundFailed, Finished }

    public struct AnomalyEvent
    {
        public AnomalyEventType Type;
        public AnomalyChange Change;
        public List<AnomalyChange> Changes;
    }

    public struct TapResult
    {
        public bool Correct;
        public int Points;
        public AnomalyChange Change;
        public bool RoundOver;
    }

    /// <summary>ANOMALY rules: rounds, anomaly selection, look-away application and tap judgement. No Unity dependencies.</summary>
    public sealed class AnomalySession
    {
        public const int RoundCount = 6;
        public const int MaxStrikes = 3;
        public const float LookAwayTimeout = 9f;
        public const float SearchLimit = 75f;
        public const int MaxCreeps = 3;

        readonly Random rng;
        public int Round { get; private set; }
        public AnomalyPhase Phase { get; private set; } = AnomalyPhase.Idle;
        public float PhaseTime { get; private set; }
        public float MemorizeDuration => Math.Max(15f, 26f - Round * 2f);
        public readonly List<AnomalyItem> Items = new List<AnomalyItem>();
        public readonly List<AnomalyChange> Changes = new List<AnomalyChange>();
        public int Strikes { get; private set; }
        public int Score { get; private set; }
        public int FoundTotal { get; private set; }
        public int MissedTotal { get; private set; }
        public int WrongTotal { get; private set; }
        public bool LastRoundCleared { get; private set; }
        readonly Dictionary<int, bool> wasVisible = new Dictionary<int, bool>();
        readonly List<float> findTimes = new List<float>();

        public AnomalySession(int seed) { rng = new Random(seed); }

        public static int ObjectCountForRound(int round) => Math.Min(10, 4 + round);
        public static int AnomaliesForRound(int round) => round <= 3 ? 1 : round <= 5 ? 2 : 3;

        public static AnomalyType[] TypesForRound(int round)
        {
            var t = new List<AnomalyType> { AnomalyType.Moved, AnomalyType.Rotated, AnomalyType.Vanished };
            if (round >= 2) t.AddRange(new[] { AnomalyType.Grew, AnomalyType.Shrank, AnomalyType.Duplicated });
            if (round >= 3) t.AddRange(new[] { AnomalyType.Transformed, AnomalyType.UpsideDown });
            if (round >= 4) t.AddRange(new[] { AnomalyType.Approached, AnomalyType.Levitated, AnomalyType.Swapped });
            return t.ToArray();
        }

        public float AverageFindTime => findTimes.Count == 0 ? 0 : findTimes.Average();
        public int Unfound => Changes.Count(c => !c.Found);

        public static bool IsRotationallySymmetric(FurnitureKind k) =>
            k == FurnitureKind.Plant || k == FurnitureKind.Lamp || k == FurnitureKind.SuspiciousPlant || k == FurnitureKind.GiantLamp;

        public static bool Applicable(AnomalyType type, AnomalyItem item, IList<AnomalyItem> all)
        {
            var def = FurnitureCatalog.Get(item.Kind);
            switch (type)
            {
                case AnomalyType.Rotated: return !IsRotationallySymmetric(item.Kind);
                case AnomalyType.Transformed: return def.Transformable;
                case AnomalyType.Swapped: return all.Any(o => o.Id != item.Id && o.Kind != item.Kind && !o.Changed);
                default: return true;
            }
        }

        /// <summary>Begin a round. The presentation layer has already spawned and anchored the items.</summary>
        public void BeginRound(IEnumerable<AnomalyItem> items)
        {
            Round++;
            Items.Clear(); Items.AddRange(items);
            Changes.Clear();
            wasVisible.Clear();
            Strikes = 0;
            SetPhase(AnomalyPhase.Memorize);
        }

        void SetPhase(AnomalyPhase p) { Phase = p; PhaseTime = 0; }

        public void SkipMemorize()
        {
            if (Phase == AnomalyPhase.Memorize) PhaseTime = MemorizeDuration;
        }

        /// <summary>Choose this round's anomalies. Unseen objects are preferred so the change can happen behind the player's back.</summary>
        public List<AnomalyChange> Plan(Func<int, bool> isVisible)
        {
            Changes.Clear();
            var types = TypesForRound(Round);
            var newest = TypesForRound(Math.Max(1, Round - 1));
            int want = AnomaliesForRound(Round);
            var used = new HashSet<int>();
            for (int n = 0; n < want; n++)
            {
                var candidates = new List<(AnomalyItem item, AnomalyType type, double w)>();
                foreach (var item in Items)
                {
                    if (used.Contains(item.Id)) continue;
                    foreach (var t in types)
                    {
                        if (!Applicable(t, item, Items.Where(i => !used.Contains(i.Id)).ToList())) continue;
                        double w = 1;
                        if (!isVisible(item.Id)) w *= 3;
                        if (!newest.Contains(t) || Round == 1) w *= 1.6; // freshly unlocked types show up more
                        if (t == AnomalyType.Transformed) w *= 1.5;      // the furniture's party trick
                        candidates.Add((item, t, w));
                    }
                }
                if (candidates.Count == 0) break;
                double total = candidates.Sum(c => c.w), roll = rng.NextDouble() * total;
                var pick = candidates[candidates.Count - 1];
                foreach (var c in candidates) { roll -= c.w; if (roll <= 0) { pick = c; break; } }

                var change = new AnomalyChange { Type = pick.type, TargetId = pick.item.Id };
                used.Add(pick.item.Id);
                if (pick.type == AnomalyType.Swapped)
                {
                    var partners = Items.Where(o => !used.Contains(o.Id) && o.Kind != pick.item.Kind).ToList();
                    var partner = partners[rng.Next(partners.Count)];
                    change.OtherId = partner.Id;
                    used.Add(partner.Id);
                }
                Changes.Add(change);
            }
            foreach (var c in Changes)
            {
                var item = Items.First(i => i.Id == c.TargetId);
                item.Changed = true;
                if (c.OtherId != 0) Items.First(i => i.Id == c.OtherId).Changed = true;
            }
            return Changes;
        }

        public List<AnomalyEvent> Tick(float dt, Func<int, bool> isVisible)
        {
            var events = new List<AnomalyEvent>();
            PhaseTime += dt;
            switch (Phase)
            {
                case AnomalyPhase.Memorize:
                    if (PhaseTime >= MemorizeDuration)
                    {
                        Plan(isVisible);
                        SetPhase(AnomalyPhase.AwaitLookAway);
                        ProcessLookAway(events, isVisible);
                    }
                    break;

                case AnomalyPhase.AwaitLookAway:
                    ProcessLookAway(events, isVisible);
                    break;

                case AnomalyPhase.Search:
                    foreach (var c in Changes)
                    {
                        if (c.Found || c.Type != AnomalyType.Approached || c.Creeps >= MaxCreeps) continue;
                        bool vis = isVisible(c.TargetId);
                        if (wasVisible.TryGetValue(c.TargetId, out var before) && before && !vis)
                        {
                            c.Creeps++;
                            events.Add(new AnomalyEvent { Type = AnomalyEventType.Creep, Change = c });
                        }
                        wasVisible[c.TargetId] = vis;
                    }
                    if (PhaseTime >= SearchLimit) events.Add(EndRound(false));
                    break;
            }
            return events;
        }

        void ProcessLookAway(List<AnomalyEvent> events, Func<int, bool> isVisible)
        {
            foreach (var c in Changes)
            {
                if (c.Applied) continue;
                if (!isVisible(c.TargetId) && (c.OtherId == 0 || !isVisible(c.OtherId)))
                {
                    c.Applied = true;
                    events.Add(new AnomalyEvent { Type = AnomalyEventType.Apply, Change = c });
                }
            }
            if (Changes.Any(c => !c.Applied) && PhaseTime >= LookAwayTimeout)
            {
                var rest = Changes.Where(c => !c.Applied).ToList();
                foreach (var c in rest) c.Applied = true;
                events.Add(new AnomalyEvent { Type = AnomalyEventType.Blackout, Changes = rest });
            }
            if (Changes.All(c => c.Applied))
            {
                SetPhase(AnomalyPhase.Search);
                foreach (var c in Changes) wasVisible[c.TargetId] = isVisible(c.TargetId);
                events.Add(new AnomalyEvent { Type = AnomalyEventType.SearchStarted });
            }
        }

        public void RegisterClone(AnomalyChange change, int cloneId) => change.CloneId = cloneId;

        public TapResult Tap(int objectId)
        {
            var r = new TapResult();
            if (Phase != AnomalyPhase.Search) return r;
            var change = Changes.FirstOrDefault(c => !c.Found && c.Involves(objectId));
            if (change != null)
            {
                change.Found = true;
                FoundTotal++;
                findTimes.Add(PhaseTime);
                int bonus = (int)Math.Max(0, 400 * (1 - PhaseTime / 45f));
                r.Correct = true; r.Change = change; r.Points = 300 + bonus;
                Score += r.Points;
                if (Changes.All(c => c.Found)) { EndRound(true); r.RoundOver = true; }
                return r;
            }
            Strikes++; WrongTotal++;
            Score = Math.Max(0, Score - 75);
            r.Points = -75;
            if (Strikes >= MaxStrikes) { EndRound(false); r.RoundOver = true; }
            return r;
        }

        /// <summary>Give up on this round (or time ran out).</summary>
        public AnomalyEvent EndRound(bool cleared)
        {
            LastRoundCleared = cleared;
            if (!cleared) MissedTotal += Changes.Count(c => !c.Found);
            else Score += 250 * Round;
            SetPhase(AnomalyPhase.RoundResult);
            return new AnomalyEvent { Type = cleared ? AnomalyEventType.RoundCleared : AnomalyEventType.RoundFailed };
        }

        public bool IsLastRound => Round >= RoundCount;

        /// <summary>After a round result: true if another round should be set up, false when the session is over.</summary>
        public bool Continue()
        {
            if (Phase != AnomalyPhase.RoundResult) return false;
            if (IsLastRound) { SetPhase(AnomalyPhase.Finished); return false; }
            SetPhase(AnomalyPhase.Idle);
            return true;
        }

        public string Rating()
        {
            int total = FoundTotal + MissedTotal;
            float ratio = total == 0 ? 0 : (float)FoundTotal / total;
            if (ratio >= 0.99f && WrongTotal <= 2) return "PERFECT OBSERVER. THE ROOM IS NERVOUS.";
            if (ratio >= 0.8f) return "ATTENTIVE. THE ROOM NOTICED YOU NOTICING.";
            if (ratio >= 0.5f) return "ADEQUATE. SOME THINGS WENT UNREPORTED.";
            return "THE ROOM IS FINE. EVERYTHING IS FINE.";
        }
    }
}
