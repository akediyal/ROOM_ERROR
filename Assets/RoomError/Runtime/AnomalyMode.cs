using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RoomError.Logic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace RoomError
{
    /// <summary>
    /// ANOMALY: furniture is anchored around the player at life size. Memorise it, turn away, and the room changes
    /// behind your back (changes are applied only to objects outside the camera view). Find what is wrong.
    /// </summary>
    public sealed class AnomalyMode : Mode
    {
        const float S = FurnitureCatalog.LifeSizeMetresPerUnit;

        sealed class Item
        {
            public int Id;
            public FurnitureKind Kind;
            public FurnitureView View;
            public Transform Anchor;
            public WorldText Tag;
            public int BaseState;
            public bool IsClone;
            public string TagText;
        }

        static readonly FurnitureKind[] pool =
        {
            FurnitureKind.Chair, FurnitureKind.Sofa, FurnitureKind.Table, FurnitureKind.Cabinet, FurnitureKind.Lamp, FurnitureKind.Plant,
            FurnitureKind.ChairLadder, FurnitureKind.InfiniteDrawer, FurnitureKind.RecursiveChair, FurnitureKind.SuspiciousPlant,
            FurnitureKind.Bench, FurnitureKind.TallChair, FurnitureKind.MurphyBed, FurnitureKind.SofaCentipede, FurnitureKind.Chair, FurnitureKind.Plant,
        };

        AnomalySession session;
        AnomalyEnvironment env;
        readonly Dictionary<int, Item> items = new Dictionary<int, Item>();
        readonly System.Random rng = new System.Random();
        int nextId = 1, cloneId = 1000;
        Vector3 startPos;
        Transform roomAnchor;
        float lostTime;
        bool started, busy;

        Text header, sub, info, countdown, hint;
        Button readyBtn, giveUpBtn;
        RectTransform hudRoot;
        readonly List<Vector3> samples = new List<Vector3>();
        int lastCount = -1;

        protected override void OnBegin()
        {
            TopBar("MODE 03 // SPATIAL OBSERVATION", "ANOMALY", Palette.Ink);
            AR.SetPlaneVisuals(true);
            AR.SetBoundaryLines(true);
            ARServices.SetGridAlpha(1);
            Sfx.Music(0.18f);
            StartCoroutine(Scan("SURVEY THE ROOM",
                "Turn slowly in a full circle and sweep the floor around you. The more floor you scan, the more of the room the furniture can occupy.",
                () => AR.HorizontalArea / 2.0f, "FURNISH THE ROOM", () => StartCoroutine(Setup()),
                () => $"FLOOR {AR.HorizontalArea:0.0} M²  ·  WALLS {AR.VerticalArea:0.0} M²"));
        }

        // ================================================================== setup

        IEnumerator Setup()
        {
            busy = true;
            ARServices.SetGridAlpha(0);
            AR.SetBoundaryLines(false);
            startPos = AR.CameraPos;
            float floor = float.IsNaN(AR.FloorY) ? AR.CameraPos.y - 1.4f : AR.FloorY;
            // One anchor for the whole room: if ARCore corrects its map, every object (and the environment)
            // moves together, so relative positions - the thing you memorise - stay exact.
            roomAnchor = Anchor(new Pose(new Vector3(startPos.x, floor, startPos.z), Quaternion.Euler(0, Quaternion.LookRotation(AR.CameraFlatForward).eulerAngles.y, 0)));
            env = AnomalyEnvironment.Create(roomAnchor, AR, new Vector3(startPos.x, floor, startPos.z), floor);
            Fx(0);
            G.Fx.SetEnabled(true);
            BuildHud();
            session = new AnomalySession(System.Environment.TickCount);
            yield return Populate(AnomalySession.ObjectCountForRound(1));
            busy = false;
            StartRound();
        }

        void Fx(float s)
        {
            G.Fx.Strangeness = s;
            Sfx.MusicPitch(1 - 0.06f * s);
            Sfx.Drone(0.08f + s * 0.25f, 1 - s * 0.1f);
        }

        void BuildHud()
        {
            hudRoot = UIKit.Rect(Ui, "AnomalyHUD");
            UIKit.Stretch(hudRoot);
            var bg = UIKit.Panel(hudRoot, new Color(0.08f, 0.08f, 0.1f, 0.6f), "HeaderBg");
            UIKit.Strip(bg.rectTransform, true, 210, 140, 20);
            header = UIKit.Label(bg.rectTransform, "", 52, Palette.Paper, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(1000, 70), new Vector2(0.5f, 1));
            sub = UIKit.Label(bg.rectTransform, "", 30, Palette.CorporateLight, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(1000, 46), new Vector2(0.5f, 1));
            info = UIKit.Label(bg.rectTransform, "", 26, Palette.Paper, TextAnchor.UpperCenter);
            UIKit.Place(info.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(1000, 40), new Vector2(0.5f, 1));
            countdown = UIKit.Label(hudRoot, "", 260, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold);
            countdown.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.5f);
            UIKit.Place(countdown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(600, 340));
            hint = UIKit.Label(hudRoot, "", 30, Palette.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            hint.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            UIKit.Place(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 300), new Vector2(980, 120));
            readyBtn = Btn(hudRoot, "I HAVE MEMORISED THE ROOM", () => session.SkipMemorize(), new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(900, 120), ButtonStyle.Primary, 34);
            giveUpBtn = Btn(hudRoot, "I CANNOT FIND IT", GiveUp, new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(700, 110), ButtonStyle.Ghost, 30);
            giveUpBtn.gameObject.SetActive(false);
        }

        /// <summary>Place furniture on detected floor around the player, spread out, at believable life size.</summary>
        IEnumerator Populate(int total)
        {
            int want = total - items.Count(i => !i.Value.IsClone);
            int placedNow = 0, attempts = 0;
            while (placedNow < want && attempts < want * 40)
            {
                attempts++;
                var kind = pool[rng.Next(pool.Length)];
                if (items.Values.Count(i => i.Kind == kind) >= 2) continue;
                if (TryFindSpot(kind, 0, null, out var pose, out var plane, attempts > want * 20))
                {
                    Spawn(kind, pose, plane);
                    placedNow++;
                    Sfx.PlayAt(SfxId.Place, pose.position, 0.5f, 0.8f + (float)rng.NextDouble() * 0.4f);
                    yield return new WaitForSeconds(0.12f);
                }
                if (attempts % 10 == 0) yield return null;
            }
            if (placedNow < want) G.Hud.Toast("SMALL ROOM DETECTED. FEWER OBJECTS ISSUED. SCAN MORE FLOOR FOR MORE.", Palette.Warning, 3.5f);
        }

        bool TryFindSpot(FurnitureKind kind, int state, Item ignore, out Pose pose, out ARPlane plane, bool relaxed, Vector3? near = null, float nearMin = 0, float nearMax = 0)
        {
            pose = default; plane = null;
            var def = FurnitureCatalog.Get(kind);
            float bestScore = float.MinValue;
            bool found = false;
            for (int i = 0; i < 24; i++)
            {
                Vector3 p; ARPlane pl;
                if (near.HasValue)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2, r = Mathf.Lerp(nearMin, nearMax, (float)rng.NextDouble());
                    p = near.Value + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    pl = null;
                }
                else if (!AR.RandomFloorPoint(rng, out p, out pl)) return false;
                var flat = new Vector3(p.x - startPos.x, 0, p.z - startPos.z);
                float dist = flat.magnitude;
                if (!near.HasValue && (dist < (relaxed ? 0.6f : 0.9f) || dist > (relaxed ? 5f : 3.5f))) continue;
                float yaw = Quaternion.LookRotation(-flat.normalized + new Vector3(0.0001f, 0, 0)).eulerAngles.y + ((float)rng.NextDouble() * 70 - 35);
                var wall = AR.NearestWall(p, 0.6f, out _);
                if (wall != null) yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(wall.normal, Vector3.up)).eulerAngles.y;
                var boxes = FurnitureView.BoxesFor(def, state, p, yaw, S);
                samples.Clear();
                var cx = new float[4]; var cz = new float[4];
                foreach (var b in boxes) { b.Corners(cx, cz); for (int k = 0; k < 4; k++) samples.Add(new Vector3(cx[k], p.y, cz[k])); samples.Add(new Vector3(b.CX, p.y, b.CZ)); }
                if (AR.FloorSupport(samples, p.y, 0.08f) < 0.8f) continue;
                if (AR.IntersectsWall(boxes, 0.03f, null, out _)) continue;
                // Spacing: keep 25 cm between pieces so they read as separate objects.
                float minGap = float.MaxValue;
                bool overlaps = false;
                foreach (var it in items.Values)
                {
                    if (it == ignore || it.View == null) continue;
                    var ob = it.View.Boxes(it.View.State, it.View.transform.position, it.View.transform.eulerAngles.y, it.View.transform.lossyScale.x);
                    foreach (var a in boxes) foreach (var b in ob) { float g = Box.Gap2D(a, b); if (Box.Penetration2D(a, b) > 0) overlaps = true; minGap = Mathf.Min(minGap, g); }
                }
                if (overlaps || minGap < 0.25f) continue;
                // Prefer spots that spread objects around the player (so you must turn to see them all).
                float score = Mathf.Min(minGap, 2f);
                if (score > bestScore) { bestScore = score; pose = new Pose(p, Quaternion.Euler(0, yaw, 0)); plane = pl; found = true; }
            }
            return found;
        }

        Item Spawn(FurnitureKind kind, Pose pose, ARPlane plane, bool clone = false, int variant = -1)
        {
            var anchor = new GameObject("Slot").transform;
            anchor.SetParent(roomAnchor != null ? roomAnchor : World, false);
            anchor.SetPositionAndRotation(pose.position, pose.rotation);
            var view = FurnitureBuilder.Build(kind, anchor, variant >= 0 ? variant : nextId);
            view.transform.localScale = Vector3.one * S;
            var item = new Item { Id = clone ? cloneId++ : nextId++, Kind = kind, View = view, Anchor = anchor, IsClone = clone };
            view.Id = item.Id;
            var def = FurnitureCatalog.Get(kind);
            item.TagText = $"{def.Code}\n{def.Name}";
            item.Tag = WorldText.Create(anchor, item.TagText, 0.07f, Palette.Ink, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.85f), 0.5f);
            item.Tag.transform.localPosition = Vector3.up * (def.Base.Height * S + 0.12f);
            item.Tag.Billboard = true;
            items[item.Id] = item;
            return item;
        }

        // ================================================================== rounds

        void StartRound()
        {
            foreach (var it in items.Values) Revert(it, false);
            session.BeginRound(items.Values.Where(i => !i.IsClone).Select(i => new AnomalyItem { Id = i.Id, Kind = i.Kind }));
            float s = (session.Round - 1) / 5f;
            Fx(s * 0.85f);
            env.SetRound(session.Round);
            CorruptTags(s);
            readyBtn.gameObject.SetActive(true);
            giveUpBtn.gameObject.SetActive(false);
            G.SetCrosshair(false);
            Sfx.Play(SfxId.Ping);
            started = true;
        }

        void CorruptTags(float s)
        {
            foreach (var it in items.Values)
            {
                if (it.Tag == null) continue;
                string t = it.TagText;
                if (s > 0.35f && rng.NextDouble() < s) t = UIKit.Corrupt(t, s * 0.6f, rng);
                if (s > 0.6f && rng.NextDouble() < 0.3) t += "\nIN STOCK: " + (rng.Next(3) == 0 ? "YES" : rng.Next(2, 9).ToString());
                it.Tag.Text.text = t;
            }
        }

        void Update()
        {
            if (!started || session == null || busy) return;
            if (AR.AnchorsLost)
            {
                lostTime += Time.deltaTime;
                hint.text = lostTime < 10 ? "THE ROOM HAS MISPLACED ITSELF. POINT AT WHERE THE FURNITURE WAS."
                                          : "STILL LOOKING. IF THE ROOM DOES NOT RETURN, PRESS ← AND SURVEY AGAIN.";
                return;
            }
            lostTime = 0;
            if (!G.Tracking || AR.Recalibrating) { hint.text = "RECALIBRATING THE ROOM. HOLD STILL. THE ROOM WILL WAIT."; return; }

            var events = session.Tick(Time.deltaTime, IsVisible);
            foreach (var e in events) HandleEvent(e);
            if (session.Phase == AnomalyPhase.Search && TouchInput.Tapped) HandleTap(TouchInput.TapPosition);
            UpdateHud();
        }

        bool IsVisible(int id)
        {
            if (!items.TryGetValue(id, out var it) || it.View == null) return false;
            return AR.IsVisible(it.View.WorldBounds(), 1.15f);
        }

        void UpdateHud()
        {
            int objCount = items.Values.Count(i => !i.IsClone);
            switch (session.Phase)
            {
                case AnomalyPhase.Memorize:
                {
                    header.text = "MEMORISE THE ROOM";
                    sub.text = $"{objCount} OBJECTS PRESENT  ·  ROUND {session.Round} / {AnomalySession.RoundCount}";
                    float left = session.MemorizeDuration - session.PhaseTime;
                    info.text = "Look around. Positions. Orientations. Sizes. Configurations. Quantities.";
                    int n = Mathf.CeilToInt(left);
                    countdown.text = left <= 5 ? n.ToString() : "";
                    if (n != lastCount && left <= 5 && n > 0) Sfx.Play(SfxId.Tick, 0.8f, 1 + (5 - n) * 0.05f);
                    lastCount = n;
                    hint.text = $"{left:0}s";
                    break;
                }
                case AnomalyPhase.AwaitLookAway:
                    header.text = "SURVEY COMPLETE";
                    sub.text = "PLEASE TURN AROUND.";
                    info.text = "";
                    countdown.text = "";
                    hint.text = Mathf.Repeat(Time.time, 1.2f) < 0.8f ? "LOOK AWAY FROM THE FURNITURE" : "";
                    readyBtn.gameObject.SetActive(false);
                    break;
                case AnomalyPhase.Search:
                {
                    header.text = session.Round >= 4 ? UIKit.Corrupt("SOMETHING IS DIFFERENT", (session.Round - 3) * 0.08f, rng) : "SOMETHING IS DIFFERENT";
                    int found = session.Changes.Count(c => c.Found);
                    string strikes = new string('●', session.Strikes) + new string('○', AnomalySession.MaxStrikes - session.Strikes);
                    sub.text = $"FIND {session.Changes.Count} ANOMAL{(session.Changes.Count == 1 ? "Y" : "IES")}  ·  FOUND {found}  ·  STRIKES {strikes}";
                    info.text = $"TIME {Mathf.Max(0, AnomalySession.SearchLimit - session.PhaseTime):0}s  ·  SCORE {session.Score:N0}";
                    countdown.text = "";
                    hint.text = "TAP THE OBJECT THAT CHANGED.\nIF SOMETHING IS MISSING, TAP WHERE IT WAS.";
                    break;
                }
            }
        }

        void HandleEvent(AnomalyEvent e)
        {
            switch (e.Type)
            {
                case AnomalyEventType.Apply:
                    Apply(e.Change);
                    break;
                case AnomalyEventType.Blackout:
                    StartCoroutine(Blackout(e.Changes));
                    break;
                case AnomalyEventType.SearchStarted:
                    StartCoroutine(SearchStarted());
                    break;
                case AnomalyEventType.Creep:
                    Creep(e.Change);
                    break;
                case AnomalyEventType.RoundFailed:
                    StartCoroutine(RoundOver(false));
                    break;
            }
        }

        IEnumerator SearchStarted()
        {
            busy = true;
            yield return new WaitForSeconds(0.4f);
            Sfx.Play(SfxId.Sting, 0.8f);
            G.Fx.Glitch(0.6f);
            Sfx.Play(SfxId.Glitch, 0.5f);
            giveUpBtn.gameObject.SetActive(true);
            G.SetCrosshair(true);
            busy = false;
        }

        IEnumerator Blackout(List<AnomalyChange> changes)
        {
            busy = true;
            env.FlickerAll();
            Sfx.Play(SfxId.Flicker, 1f);
            G.SetBlackout(0.9f);
            G.Fx.Dip(1f);
            env.SetBlackout(true);
            yield return new WaitForSeconds(0.35f);
            foreach (var c in changes) Apply(c);
            yield return new WaitForSeconds(0.45f);
            Sfx.Play(SfxId.Flicker, 0.7f);
            env.SetBlackout(false);
            G.SetBlackout(0);
            busy = false;
        }

        // ================================================================== applying anomalies

        void Apply(AnomalyChange c)
        {
            if (!items.TryGetValue(c.TargetId, out var it)) return;
            var t = it.View.transform;
            switch (c.Type)
            {
                case AnomalyType.Moved:
                    if (TryFindSpot(it.Kind, it.View.State, it, out var pose, out _, true, it.Anchor.position, 0.45f, 0.95f))
                        t.SetPositionAndRotation(pose.position, Quaternion.Euler(0, t.eulerAngles.y, 0));
                    else { c.Type = AnomalyType.Rotated; Apply(c); }
                    break;
                case AnomalyType.Rotated:
                    t.rotation = Quaternion.Euler(0, t.eulerAngles.y + (rng.Next(2) == 0 ? 1 : -1) * (70 + rng.Next(60)), 0);
                    break;
                case AnomalyType.Vanished:
                    it.View.SetVisible(false);
                    if (it.Tag) it.Tag.gameObject.SetActive(false);
                    break;
                case AnomalyType.Grew:
                    t.localScale = Vector3.one * S * 1.45f;
                    break;
                case AnomalyType.Shrank:
                    t.localScale = Vector3.one * S * 0.55f;
                    break;
                case AnomalyType.Duplicated:
                {
                    if (TryFindSpot(it.Kind, it.View.State, null, out var p, out var pl, true, it.Anchor.position, 0.5f, 1.1f))
                    {
                        var clone = Spawn(it.Kind, p, pl, true, it.Id);
                        clone.View.transform.rotation = t.rotation;
                        clone.View.SetState(it.View.State, false);
                        session.RegisterClone(c, clone.Id);
                    }
                    else { c.Type = AnomalyType.Grew; Apply(c); }
                    break;
                }
                case AnomalyType.Transformed:
                    it.View.SetState(it.View.Def.NextState(it.View.State), false);
                    break;
                case AnomalyType.UpsideDown:
                {
                    float h = it.View.Def.States[it.View.State].Height * S;
                    t.localRotation = Quaternion.Euler(0, 0, 180);
                    t.localPosition = Vector3.up * h;
                    break;
                }
                case AnomalyType.Approached:
                    Creep(c);
                    break;
                case AnomalyType.Levitated:
                    t.localPosition += Vector3.up * 0.4f;
                    var lev = it.View.gameObject.AddComponent<Levitate>();
                    lev.BaseY = t.localPosition.y;
                    break;
                case AnomalyType.Swapped:
                    if (items.TryGetValue(c.OtherId, out var other))
                    {
                        var ta = t; var tb = other.View.transform;
                        var pa = ta.position; var ra = ta.rotation;
                        ta.SetPositionAndRotation(tb.position, tb.rotation);
                        tb.SetPositionAndRotation(pa, ra);
                    }
                    break;
            }
            c.AppliedAt = Time.time;
        }

        void Creep(AnomalyChange c)
        {
            if (!items.TryGetValue(c.TargetId, out var it)) return;
            var t = it.View.transform;
            var cam = AR.CameraPos;
            var to = new Vector3(cam.x - t.position.x, 0, cam.z - t.position.z);
            float d = to.magnitude;
            if (d < 0.8f) return;
            float step = Mathf.Min(d * 0.35f, d - 0.7f);
            var np = t.position + to.normalized * step;
            np.y = t.position.y;
            t.position = np;
            t.rotation = Quaternion.LookRotation(to.normalized); // it faces you now
        }

        void Revert(Item it, bool animate)
        {
            if (it.View == null) return;
            var lev = it.View.GetComponent<Levitate>();
            if (lev) Destroy(lev);
            it.View.SetVisible(true);
            if (it.Tag) it.Tag.gameObject.SetActive(true);
            if (it.View.State != it.BaseState) it.View.SetState(it.BaseState, animate);
            if (animate) StartCoroutine(Restore(it.View.transform));
            else
            {
                it.View.transform.localPosition = Vector3.zero;
                it.View.transform.localRotation = Quaternion.identity;
                it.View.transform.localScale = Vector3.one * S;
            }
        }

        IEnumerator Restore(Transform t)
        {
            var p0 = t.localPosition; var r0 = t.localRotation; var s0 = t.localScale;
            float k = 0;
            while (k < 1 && t != null)
            {
                k += Time.deltaTime / 0.6f;
                float e = 1 - Mathf.Pow(1 - Mathf.Clamp01(k), 3);
                t.localPosition = Vector3.Lerp(p0, Vector3.zero, e) + Random.insideUnitSphere * 0.01f * (1 - e);
                t.localRotation = Quaternion.Slerp(r0, Quaternion.identity, e);
                t.localScale = Vector3.Lerp(s0, Vector3.one * S, e);
                yield return null;
            }
        }

        // ================================================================== search

        void HandleTap(Vector2 screen)
        {
            var ray = AR.Cam.ScreenPointToRay(screen);
            if (!Physics.Raycast(ray, out var hit, 15f)) return;
            var fv = hit.collider.GetComponentInParent<FurnitureView>();
            if (fv == null || !items.ContainsKey(fv.Id)) return;
            var r = session.Tap(fv.Id);
            if (r.Correct)
            {
                Sfx.PlayAt(SfxId.Found, fv.transform.position);
                G.Fx.Glitch(0.5f);
                G.Hud.Award("ANOMALY CORRECTED  +" + r.Points, Palette.Valid);
                G.Hud.Toast(Describe(r.Change), Palette.Paper);
                ResolveChange(r.Change, true);
            }
            else if (r.Points < 0)
            {
                Sfx.PlayAt(SfxId.Wrong, fv.transform.position);
                G.Hud.Toast($"THAT OBJECT IS CORRECT.  STRIKE {session.Strikes}/{AnomalySession.MaxStrikes}", Palette.Invalid);
                StartCoroutine(Shake(fv.transform));
            }
            if (r.RoundOver) StartCoroutine(RoundOver(session.LastRoundCleared));
        }

        static string Describe(AnomalyChange c)
        {
            switch (c.Type)
            {
                case AnomalyType.Moved: return "IT HAD MOVED.";
                case AnomalyType.Rotated: return "IT HAD TURNED.";
                case AnomalyType.Vanished: return "IT WAS MISSING.";
                case AnomalyType.Grew: return "IT HAD GROWN.";
                case AnomalyType.Shrank: return "IT HAD SHRUNK.";
                case AnomalyType.Duplicated: return "THERE WERE TWO.";
                case AnomalyType.Transformed: return "IT HAD RECONFIGURED ITSELF.";
                case AnomalyType.UpsideDown: return "IT WAS UPSIDE DOWN.";
                case AnomalyType.Approached: return "IT WAS GETTING CLOSER.";
                case AnomalyType.Levitated: return "IT WAS NOT TOUCHING THE FLOOR.";
                case AnomalyType.Swapped: return "THEY HAD SWAPPED PLACES.";
                default: return "CORRECTED.";
            }
        }

        void ResolveChange(AnomalyChange c, bool animate)
        {
            if (items.TryGetValue(c.TargetId, out var it)) Revert(it, animate);
            if (c.OtherId != 0 && items.TryGetValue(c.OtherId, out var o)) Revert(o, animate);
            if (c.CloneId != 0 && items.TryGetValue(c.CloneId, out var clone))
            {
                items.Remove(c.CloneId);
                StartCoroutine(Dissolve(clone));
            }
        }

        IEnumerator Dissolve(Item clone)
        {
            float k = 0;
            var t = clone.View.transform;
            var s0 = t.localScale;
            while (k < 1 && t != null) { k += Time.deltaTime / 0.5f; float r = Mathf.Max(0.01f, 1 - k); t.localScale = new Vector3(s0.x * r, s0.y * (1 + k * 2), s0.z * r); yield return null; }
            if (clone.Anchor != null) Destroy(clone.Anchor.gameObject);
        }

        IEnumerator Shake(Transform t)
        {
            var p = t.localPosition;
            for (float k = 0; k < 0.3f && t != null; k += Time.deltaTime) { t.localPosition = p + new Vector3(Mathf.Sin(k * 80) * 0.01f, 0, 0); yield return null; }
            if (t != null) t.localPosition = p;
        }

        void GiveUp()
        {
            if (session.Phase != AnomalyPhase.Search) return;
            session.EndRound(false);
            StartCoroutine(RoundOver(false));
        }

        IEnumerator RoundOver(bool cleared)
        {
            busy = true;
            giveUpBtn.gameObject.SetActive(false);
            G.SetCrosshair(false);
            if (!cleared)
            {
                // Reveal what was missed, then put the room back.
                var reveal = new List<(FurnitureView v, WorldText label)>();
                foreach (var c in session.Changes.Where(c => !c.Found))
                {
                    var ids = new[] { c.TargetId, c.CloneId, c.OtherId };
                    foreach (var id in ids)
                    {
                        if (id == 0 || !items.TryGetValue(id, out var it)) continue;
                        it.View.SetVisible(true);
                        it.View.SetGhost(Palette.Ghost(false));
                        var lbl = WorldText.Create(World, "ANOMALY: " + c.Type.ToString().ToUpperInvariant(), 0.08f, Palette.Invalid, new Color(0, 0, 0, 0.6f), 0.9f);
                        lbl.transform.position = it.View.WorldBounds().center + Vector3.up * (it.View.WorldBounds().extents.y + 0.2f);
                        lbl.Billboard = true;
                        reveal.Add((it.View, lbl));
                    }
                }
                header.text = "ANOMALY UNREPORTED";
                sub.text = "THE ROOM HAS BEEN RESET FOR YOUR CONVENIENCE.";
                Sfx.Play(SfxId.Sting, 0.6f, 0.8f);
                yield return new WaitForSeconds(3.2f);
                foreach (var (v, l) in reveal) { if (v) v.ClearGhost(); if (l) Destroy(l.gameObject); }
                foreach (var c in session.Changes.Where(c => !c.Found)) ResolveChange(c, true);
            }
            else
            {
                header.text = "ROOM RESTORED";
                sub.text = "THANK YOU FOR YOUR OBSERVATION.";
                Sfx.Play(SfxId.Complete, 0.7f);
            }
            yield return new WaitForSeconds(1.2f);

            bool more = session.Continue();
            if (!more) { ShowFinal(); yield break; }
            var rows = new List<(string, string)>
            {
                ("ROUND", $"{session.Round} / {AnomalySession.RoundCount}"),
                ("RESULT", cleared ? "CLEARED" : "MISSED"),
                ("FOUND / MISSED", $"{session.FoundTotal} / {session.MissedTotal}"),
                ("SCORE", session.Score.ToString("N0")),
            };
            bool go = false;
            Report(cleared ? "ROUND CLEARED" : "ROUND FAILED", "NEXT ROUND: MORE OBJECTS. STRANGER CHANGES.", rows, NextRoundWarning(session.Round + 1),
                ("MENU", Quit, ButtonStyle.Secondary), ("NEXT ROUND", () => go = true, ButtonStyle.Primary));
            while (!go) yield return null;
            yield return Populate(AnomalySession.ObjectCountForRound(session.Round + 1));
            busy = false;
            StartRound();
        }

        static string NextRoundWarning(int r)
        {
            switch (r)
            {
                case 2: return "THINGS MAY NOW GROW, SHRINK OR MULTIPLY.";
                case 3: return "FURNITURE MAY RECONFIGURE ITSELF.";
                case 4: return "SOME FURNITURE MAY APPROACH.";
                case 5: return "TWO THINGS WILL BE WRONG.";
                default: return "EVERYTHING IS FINE.";
            }
        }

        void ShowFinal()
        {
            Sfx.Play(SfxId.Complete);
            int best = PlayerPrefs.GetInt("anomaly_best", 0);
            if (session.Score > best) PlayerPrefs.SetInt("anomaly_best", session.Score);
            var rows = new List<(string, string)>
            {
                ("ANOMALIES FOUND", session.FoundTotal.ToString()),
                ("ANOMALIES MISSED", session.MissedTotal.ToString()),
                ("FALSE REPORTS", session.WrongTotal.ToString()),
                ("AVG RESPONSE", $"{session.AverageFindTime:0.0} S"),
                ("SCORE", session.Score.ToString("N0")),
            };
            header.text = "OBSERVATION REPORT";
            sub.text = "THE ROOM WILL REMEMBER YOU.";
            Report("OBSERVATION REPORT", $"6 ROUNDS  ·  BEST {Mathf.Max(best, session.Score):N0}", rows, session.Rating(),
                ("MENU", Quit, ButtonStyle.Secondary), ("AGAIN", () => G.StartMode<AnomalyMode>(), ButtonStyle.Primary));
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (G != null) { G.Fx.SetEnabled(false); G.SetBlackout(0); G.SetCrosshair(false); }
            Sfx.Drone(0);
            Sfx.MusicPitch(1);
        }
    }

    public sealed class Levitate : MonoBehaviour
    {
        public float BaseY;
        void Update()
        {
            var p = transform.localPosition;
            p.y = BaseY + Mathf.Sin(Time.time * 1.3f) * 0.04f;
            transform.localPosition = p;
            transform.Rotate(0, Time.deltaTime * 8f, 0, Space.World);
        }
    }
}
