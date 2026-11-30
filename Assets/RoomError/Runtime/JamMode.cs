using System.Collections.Generic;
using System.Linq;
using RoomError.Logic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace RoomError
{
    /// <summary>
    /// ROOM JAM: the player's actual room is the board. Furniture arrives piece by piece at believable life size;
    /// detected floor polygons decide what is supported, detected walls block (and host wall pieces),
    /// placed pieces collide with oriented boxes. Every piece is individually anchored.
    /// </summary>
    public sealed class JamMode : Mode
    {
        const float S = FurnitureCatalog.LifeSizeMetresPerUnit;

        enum Phase { Scan, Play, Summary }
        Phase phase;
        JamSession jam;
        readonly List<(FurnitureView view, Transform anchor)> placed = new List<(FurnitureView, Transform)>();

        FurnitureView ghost;
        FurnitureKind ghostKind;
        int state;
        float yawOffset, twistAcc;
        bool valid, onWall, elevated;
        Pose ghostPose;
        ARPlane ghostPlane;
        List<Box> ghostBoxes = new List<Box>();
        float wallGap = float.MaxValue;
        string reason = "";
        int variantCounter;

        LineRenderer gapLine;
        WorldText gapLabel;
        readonly List<Vector3> samples = new List<Vector3>(32);
        readonly float[] cx = new float[4], cz = new float[4];
        // Smoothed aim: the preview glides instead of jumping with every raycast or plane correction.
        Vector3 smoothAim; bool aimInit; ARPlane aimPlane;
        float smoothYaw; bool yawInit;

        Text scoreText, statusText, cardName, cardInfo, cardNext, hintText;
        Image weirdBar;
        Button placeBtn, transformBtn, rerollBtn, undoBtn;
        RectTransform playUi, popup;

        protected override void OnBegin()
        {
            TopBar("MODE 02 // REAL-SPACE PACKING", "ROOM JAM", Palette.Accent);
            AR.SetPlaneVisuals(true);
            AR.SetBoundaryLines(true);
            ARServices.SetGridAlpha(1);
            Sfx.Music(0.22f);
            phase = Phase.Scan;
            StartCoroutine(Scan("SURVEY YOUR ROOM",
                "Walk slowly and sweep the phone across the floor. Point at walls too: some furniture belongs on them. You can keep scanning while you play.",
                () => AR.HorizontalArea / 1.0f, "BEGIN FURNISHING", BeginPlay,
                () => $"FLOOR {AR.HorizontalArea:0.0} M²  ·  WALLS {AR.VerticalArea:0.0} M²  ·  {AR.PlaneCount} SURFACES"));
        }

        // ================================================================== setup

        void BeginPlay()
        {
            phase = Phase.Play;
            jam = new JamSession(System.Environment.TickCount);
            ARServices.SetGridAlpha(0.7f);   // shown only around the aim point (see SetGridFocus)
            AR.SetBoundaryLines(false);       // plane outlines growing during play read as "the floor moving"
            G.SetCrosshair(true);
            BuildUi();
            BuildMeasure();
            RebuildGhost();
            G.Hud.Toast("ROOM ACCEPTED. BEGIN FURNISHING.", Palette.Paper, 3f);
        }

        void BuildMeasure()
        {
            var go = new GameObject("GapMeasure");
            go.transform.SetParent(World, false);
            gapLine = go.AddComponent<LineRenderer>();
            gapLine.sharedMaterial = Palette.Unlit(new Color(1f, 0.95f, 0.5f, 0.95f));
            gapLine.widthMultiplier = 0.006f;
            gapLine.positionCount = 2;
            gapLine.useWorldSpace = true;
            gapLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gapLabel = WorldText.Create(World, "", 0.035f, new Color(1f, 0.95f, 0.5f), new Color(0.1f, 0.1f, 0.12f, 0.75f), 0.22f);
            gapLabel.Billboard = true; gapLabel.YawOnly = false;
            gapLine.enabled = false; gapLabel.gameObject.SetActive(false);
        }

        void BuildUi()
        {
            playUi = UIKit.Rect(Ui, "PlayUI");
            UIKit.Stretch(playUi);
            scoreText = UIKit.Label(Ui, "0", 44, Palette.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(scoreText.rectTransform, new Vector2(1, 1), new Vector2(-30, -65), new Vector2(330, 60), new Vector2(1, 0.5f));

            var statusBg = UIKit.Panel(playUi, new Color(0.14f, 0.15f, 0.18f, 0.7f), "Status");
            UIKit.Strip(statusBg.rectTransform, true, 64, 132);
            statusText = UIKit.Label(statusBg.rectTransform, "", 26, Palette.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(statusText.rectTransform, 20, 0, 20, 0);

            hintText = UIKit.Label(playUi, "", 34, Palette.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            hintText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            UIKit.Place(hintText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(940, 120));

            var card = Card(playUi, new Vector2(0.5f, 0), Vector2.zero, new Vector2(1040, 230));
            card.rectTransform.pivot = new Vector2(0.5f, 0);
            card.rectTransform.anchoredPosition = new Vector2(0, 250);
            var tag = UIKit.Label(card.rectTransform, "NOW DELIVERING", 22, Palette.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(tag.rectTransform, new Vector2(0, 1), new Vector2(36, -18), new Vector2(400, 30), new Vector2(0, 1));
            cardName = UIKit.Label(card.rectTransform, "", 38, Palette.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(cardName.rectTransform, new Vector2(0, 1), new Vector2(36, -50), new Vector2(970, 50), new Vector2(0, 1));
            cardInfo = UIKit.Label(card.rectTransform, "", 25, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(cardInfo.rectTransform, new Vector2(0, 1), new Vector2(36, -104), new Vector2(970, 70), new Vector2(0, 1));
            cardNext = UIKit.Label(card.rectTransform, "", 23, Palette.InkSoft, TextAnchor.UpperLeft, FontStyle.Italic);
            UIKit.Place(cardNext.rectTransform, new Vector2(0, 1), new Vector2(36, -180), new Vector2(700, 36), new Vector2(0, 1));
            var wlabel = UIKit.Label(card.rectTransform, "WEIRDNESS", 20, Palette.InkSoft, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(wlabel.rectTransform, new Vector2(1, 1), new Vector2(-250, -30), new Vector2(200, 30), new Vector2(1, 1));
            var wtrack = UIKit.Panel(card.rectTransform, Palette.PaperDark, "WeirdTrack");
            UIKit.Place(wtrack.rectTransform, new Vector2(1, 1), new Vector2(-36, -32), new Vector2(200, 22), new Vector2(1, 1));
            weirdBar = UIKit.Panel(wtrack.rectTransform, Palette.Accent, "Weird");
            weirdBar.rectTransform.anchorMin = Vector2.zero; weirdBar.rectTransform.anchorMax = new Vector2(0.2f, 1);
            weirdBar.rectTransform.offsetMin = weirdBar.rectTransform.offsetMax = Vector2.zero;

            var rotate = Btn(playUi, "ROTATE ⟲", () => { yawOffset += 45; Sfx.Play(SfxId.Rotate); }, new Vector2(0, 0), new Vector2(40, 120), new Vector2(300, 120), ButtonStyle.Secondary, 34);
            ((RectTransform)rotate.transform).pivot = new Vector2(0, 0.5f);
            transformBtn = Btn(playUi, "TRANSFORM", TransformGhost, new Vector2(0.5f, 0), new Vector2(-5, 120), new Vector2(330, 120), ButtonStyle.Secondary, 30);
            ((RectTransform)transformBtn.transform).pivot = new Vector2(0.5f, 0.5f);
            placeBtn = Btn(playUi, "PLACE", Place, new Vector2(1, 0), new Vector2(-40, 120), new Vector2(330, 120), ButtonStyle.Accent, 44);
            ((RectTransform)placeBtn.transform).pivot = new Vector2(1, 0.5f);

            rerollBtn = Btn(Ui, "SKIP", Reroll, new Vector2(1, 1), new Vector2(-30, -400), new Vector2(220, 80), ButtonStyle.Ghost, 28);
            ((RectTransform)rerollBtn.transform).pivot = new Vector2(1, 0.5f);
            undoBtn = Btn(Ui, "UNDO", UndoLast, new Vector2(1, 1), new Vector2(-30, -490), new Vector2(220, 80), ButtonStyle.Ghost, 28);
            ((RectTransform)undoBtn.transform).pivot = new Vector2(1, 0.5f);
            var finish = Btn(Ui, "FINISH", ShowSummary, new Vector2(1, 1), new Vector2(-30, -580), new Vector2(220, 80), ButtonStyle.Ghost, 28);
            ((RectTransform)finish.transform).pivot = new Vector2(1, 0.5f);
        }

        void RefreshCard()
        {
            var def = FurnitureCatalog.Get(jam.Current);
            var st = def.States[state];
            cardName.text = def.Name;
            string dims = $"{st.Width * S:0.00} × {st.Depth * S:0.00} × {st.Height * S:0.00} M";
            string mount = def.Mount == Mount.Wall ? "  ·  <color=#2F5DA8>WALL-MOUNTED</color>" : "";
            cardInfo.text = $"{def.Code}  ·  {(def.Transformable ? st.Name + "  ·  " : "")}{dims}{mount}\n“{def.Tagline}”  ·  {def.Value} PTS";
            cardNext.text = "NEXT: " + FurnitureCatalog.Get(jam.Next).Name;
            weirdBar.rectTransform.anchorMax = new Vector2(0.15f + 0.85f * def.Weirdness / 3f, 1);
            transformBtn.interactable = def.Transformable;
            UIKit.SetButtonText(transformBtn, def.Transformable ? def.VerbFor(state) : "STATIC");
            UIKit.SetButtonText(rerollBtn, $"SKIP ({jam.Rerolls})");
            rerollBtn.interactable = jam.Rerolls > 0;
            undoBtn.interactable = jam.Count > 0;
        }

        void RebuildGhost()
        {
            if (ghost != null) Destroy(ghost.gameObject);
            ghostKind = jam.Current;
            state = 0;
            yawInit = false;
            ghost = FurnitureBuilder.Build(ghostKind, World, variantCounter);
            ghost.transform.localScale = Vector3.one * S;
            ghost.SetCollidersEnabled(false);
            ghost.SetGhost(Palette.Ghost(null));
            ghost.gameObject.SetActive(false);
            RefreshCard();
        }

        // ================================================================== frame

        void Update()
        {
            if (phase != Phase.Play || ghost == null) return;
            twistAcc += TouchInput.TwistDegrees;
            if (Mathf.Abs(twistAcc) > 1) { yawOffset += twistAcc; twistAcc = 0; }
            if (TouchInput.Tapped) HandleTap(TouchInput.TapPosition);
            Evaluate();
            UpdateStatus();
        }

        bool lastFloorValid;

        void Evaluate()
        {
            var def = ghost.Def;
            valid = false; onWall = false; elevated = false; wallGap = float.MaxValue;
            gapLine.enabled = false; gapLabel.gameObject.SetActive(false);
            bool hit = AR.RaycastPlane(AR.ScreenCentre, out var pose, out var plane, true, true);
            if (hit)
            {
                var raw = pose.position;
                bool newSurface = plane != aimPlane && Mathf.Abs(raw.y - smoothAim.y) > 0.08f;
                if (!aimInit || newSurface || (raw - smoothAim).magnitude > 0.6f) smoothAim = raw;
                else
                {
                    smoothAim = Vector3.Lerp(smoothAim, raw, 1 - Mathf.Exp(-Time.deltaTime * 14f));
                    smoothAim.y = raw.y; // stay on the surface height, no vertical drift
                }
                aimInit = true; aimPlane = plane;
                pose = new Pose(smoothAim, pose.rotation);
                ARServices.SetGridFocus(smoothAim, 0.9f);
            }
            else { aimInit = false; ARServices.SetGridFocus(Vector3.zero, 0); }
            if (AR.Recalibrating)
            {
                ghost.gameObject.SetActive(false);
                Hint("RECALIBRATING THE ROOM. HOLD STILL AND POINT AT TEXTURED SURFACES.", null);
                return;
            }
            if (!hit)
            {
                ghost.gameObject.SetActive(false);
                Hint(def.Mount == Mount.Wall ? "AIM AT A WALL. MOVE SIDEWAYS TO HELP DETECT IT." : "AIM AT THE FLOOR. SCAN HERE IF NO GRID APPEARS.", null);
                return;
            }
            bool vertical = plane.alignment == PlaneAlignment.Vertical;
            if (def.Mount == Mount.Wall && !vertical) { ghost.gameObject.SetActive(false); Hint("WALL-MOUNTED ITEM. AIM AT A WALL.", false); return; }
            if (def.Mount == Mount.Floor && vertical) { ghost.gameObject.SetActive(false); Hint("FLOOR ITEM. AIM AT THE FLOOR (OR A TABLE).", false); return; }

            ghost.gameObject.SetActive(true);
            ghostPlane = plane;
            if (vertical) EvaluateWall(pose, plane);
            else EvaluateFloor(pose, plane);

            ghost.transform.SetPositionAndRotation(ghostPose.position, ghostPose.rotation);
            ghost.SetGhost(Palette.Ghost(valid));
            placeBtn.interactable = valid && G.Tracking && !AR.Recalibrating;
            G.SetCrosshair(true, valid ? new Color(0.6f, 1f, 0.75f, 0.95f) : new Color(1f, 0.6f, 0.6f, 0.95f));
            ShowGap();
        }

        void EvaluateFloor(Pose pose, ARPlane plane)
        {
            var pos = pose.position;
            var toCam = AR.CameraPos - pos; toCam.y = 0;
            float faceYaw = (toCam.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toCam).eulerAngles.y : 0) + yawOffset;
            smoothYaw = yawInit ? Mathf.LerpAngle(smoothYaw, faceYaw, 1 - Mathf.Exp(-Time.deltaTime * 6f)) : faceYaw;
            yawInit = true;
            float yaw = smoothYaw;

            // Snap against a nearby wall: back to the wall, flush. Showroom-tidy.
            var wall = AR.NearestWall(pos, 0.55f, out float wd);
            if (wall != null)
            {
                float wallYaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(wall.normal, Vector3.up)).eulerAngles.y;
                float rel = Mathf.Round(Mathf.DeltaAngle(wallYaw, yaw) / 90f) * 90f;
                yaw = wallYaw + rel;
                var boxesAt = ghost.Boxes(state, pos, yaw, S);
                float minD = float.MaxValue;
                foreach (var b in boxesAt)
                {
                    b.Corners(cx, cz);
                    for (int i = 0; i < 4; i++) minD = Mathf.Min(minD, Vector3.Dot(new Vector3(cx[i], pos.y, cz[i]) - wall.transform.position, wall.normal));
                }
                if (minD < 0.25f) { pos += Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized * (0.012f - minD); wallGap = 0.012f; }
                else wallGap = minD;
            }

            ghostPose = new Pose(pos, Quaternion.Euler(0, yaw, 0));
            ghostBoxes = ghost.Boxes(state, pos, yaw, S);
            elevated = !float.IsNaN(AR.FloorY) && pos.y > AR.FloorY + 0.25f;

            // Support: corners, edge midpoints and centre of every box must lie on detected surface at this height.
            samples.Clear();
            foreach (var b in ghostBoxes)
            {
                b.Corners(cx, cz);
                for (int i = 0; i < 4; i++) samples.Add(new Vector3(cx[i], pos.y, cz[i]));
                samples.Add(new Vector3(b.CX, pos.y, b.CZ));
                samples.Add(new Vector3((cx[0] + cx[1]) / 2, pos.y, (cz[0] + cz[1]) / 2));
                samples.Add(new Vector3((cx[2] + cx[3]) / 2, pos.y, (cz[2] + cz[3]) / 2));
                samples.Add(new Vector3((cx[0] + cx[2]) / 2, pos.y, (cz[0] + cz[2]) / 2));
                samples.Add(new Vector3((cx[1] + cx[3]) / 2, pos.y, (cz[1] + cz[3]) / 2));
            }
            float support = AR.FloorSupport(samples, pos.y);
            // Hysteresis: once valid, stay valid down to 62% so the preview does not flicker at the edge of the scan.
            if (support < (lastFloorValid ? 0.62f : 0.72f)) { Hint($"INSUFFICIENT FLOOR DATA ({support * 100:0}% SUPPORTED). SCAN AROUND IT.", false); return; }
            if (AR.IntersectsWall(ghostBoxes, 0.04f, null, out _)) { Hint("INTERSECTS A WALL", false); return; }
            int hitIdx = jam.FindCollision(ghostBoxes);
            if (hitIdx >= 0) { Hint("COLLISION: " + FurnitureCatalog.Get(jam.Placed[hitIdx].Kind).Name, false); return; }
            valid = true;
            lastFloorValid = true;
            var preview = jam.Evaluate(ghost.Def.Kind, state, ghostBoxes, false, elevated, wallGap);
            Hint(PreviewText(preview), true);
        }

        void EvaluateWall(Pose pose, ARPlane wall)
        {
            var def = ghost.Def;
            var n = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
            float yaw = Quaternion.LookRotation(n).eulerAngles.y;
            var st = def.States[state];
            float h = st.Height * S;
            float baseY = pose.position.y - h * 0.5f;
            float minBase = float.IsNaN(AR.FloorY) ? baseY : AR.FloorY + 0.15f;
            baseY = Mathf.Max(baseY, minBase);
            var pos = new Vector3(pose.position.x, baseY, pose.position.z) + n * 0.005f;
            ghostPose = new Pose(pos, Quaternion.Euler(0, yaw, 0));
            ghostBoxes = ghost.Boxes(state, pos, yaw, S);
            onWall = true;

            samples.Clear();
            var right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            var pv = def.Pivot;
            float left = -(pv.X + 0.5f) * S, rightEdge = (st.Width - pv.X - 0.5f) * S;
            for (int i = 0; i <= 4; i++)
                for (int k = 0; k <= 2; k++)
                    samples.Add(pos + right * Mathf.Lerp(left, rightEdge, i / 4f) + Vector3.up * (h * k / 2f));
            float support = AR.WallSupport(wall, samples);
            if (support < 0.6f) { Hint($"WALL NOT FULLY DETECTED ({support * 100:0}%). SWEEP ACROSS IT.", false); return; }
            if (AR.IntersectsWall(ghostBoxes, 0.04f, wall, out _)) { Hint("INTERSECTS ANOTHER WALL", false); return; }
            int hitIdx = jam.FindCollision(ghostBoxes);
            if (hitIdx >= 0) { Hint("COLLISION: " + FurnitureCatalog.Get(jam.Placed[hitIdx].Kind).Name, false); return; }
            valid = true;
            var preview = jam.Evaluate(def.Kind, state, ghostBoxes, true, false);
            Hint(PreviewText(preview), true);
        }

        static string PreviewText(JamAward a)
        {
            var extras = a.Labels.Skip(1).ToList();
            return extras.Count == 0 ? "FITS" : string.Join("  ·  ", extras);
        }

        void Hint(string text, bool? ok)
        {
            hintText.text = ok == true ? $"<color=#B9F6CA>{text}</color>" : ok == false ? $"<color=#FF8A80>{text}</color>" : text;
            if (ok != true) { placeBtn.interactable = false; valid = false; lastFloorValid = false; }
            if (ok == null) G.SetCrosshair(true, new Color(1, 1, 1, 0.75f));
        }

        /// <summary>Planning-software dimension line from the ghost to its nearest neighbour.</summary>
        void ShowGap()
        {
            if (ghostBoxes.Count == 0 || jam.Placed.Count == 0) return;
            float best = float.MaxValue; Box a = default, b = default;
            foreach (var p in jam.Placed)
                foreach (var ob in p.Boxes)
                    foreach (var gb in ghostBoxes)
                    {
                        if (!Box.VerticalOverlap(gb, ob)) continue;
                        float g = Box.Gap2D(gb, ob);
                        if (g < best) { best = g; a = gb; b = ob; }
                    }
            if (best > 0.6f || best <= 0.001f) return;
            Box.GapAxis(a, b, out var nx, out var nz);
            float y = Mathf.Max(a.YMin, b.YMin) + 0.03f;
            float ext = a.ProjectedHalfExtent(nx, nz);
            var p0 = new Vector3(a.CX + nx * ext, y, a.CZ + nz * ext);
            var p1 = p0 + new Vector3(nx, 0, nz) * best;
            gapLine.enabled = true;
            gapLine.SetPosition(0, p0); gapLine.SetPosition(1, p1);
            gapLabel.gameObject.SetActive(true);
            gapLabel.transform.position = (p0 + p1) * 0.5f + Vector3.up * 0.06f;
            gapLabel.Text.text = $"{best * 100:0.0} CM";
        }

        void UpdateStatus()
        {
            scoreText.text = jam.Score.ToString("N0");
            float cap = AR.HorizontalArea > 0.1f ? jam.FloorArea / AR.HorizontalArea * 100f : 0;
            string capText = cap > 100 ? $"<color=#FFB199>{cap:0}% (THIS IS FINE)</color>" : $"{cap:0}%";
            statusText.text = $"PIECES {jam.Count}  ·  FLOOR CLAIMED {jam.FloorArea:0.00} M²  ·  CAPACITY {capText}";
        }

        // ================================================================== actions

        void TransformGhost()
        {
            if (!ghost.Def.Transformable) return;
            state = ghost.Def.NextState(state);
            ghost.SetState(state, true);
            RefreshCard();
        }

        void Reroll()
        {
            if (!jam.Reroll()) { Sfx.Play(SfxId.Invalid); return; }
            Sfx.Play(SfxId.Whoosh);
            G.Hud.Toast("DELIVERY RETURNED TO SENDER.");
            variantCounter++;
            RebuildGhost();
        }

        void Place()
        {
            if (!valid || phase != Phase.Play) return;
            var kind = ghost.Def.Kind;
            var anchor = Anchor(ghostPose);
            var view = FurnitureBuilder.Build(kind, anchor, variantCounter++);
            view.transform.localPosition = Vector3.zero;
            view.transform.localRotation = Quaternion.identity;
            view.transform.localScale = Vector3.one * S;
            view.SetState(state, false);
            view.Id = jam.Count;
            var award = jam.Commit(kind, state, new List<Box>(ghostBoxes), onWall, elevated, wallGap);
            placed.Add((view, anchor));
            StartCoroutine(Pop(view));
            Sfx.PlayAt(SfxId.Place, ghostPose.position, 1f, kind == FurnitureKind.Lamp || kind == FurnitureKind.Plant ? 1.2f : 0.85f);
            if (award.Tight || award.Unusual) Sfx.PlayAt(SfxId.Tight, ghostPose.position);
            for (int i = 0; i < award.Labels.Count; i++)
            {
                var col = i == 0 ? Palette.Paper : award.Labels[i].StartsWith("TIGHT") ? Palette.Valid : award.Labels[i].StartsWith("UNUSUAL") ? Palette.Warning : Palette.CorporateLight;
                G.Hud.Award(i == 0 ? "+" + FurnitureCatalog.Get(kind).Value : award.Labels[i], col, -i * 80);
            }
            var wt = WorldText.Create(World, "+" + award.Points, 0.08f, Palette.Warning, null, 0.6f);
            wt.transform.position = ghostPose.position + Vector3.up * (FurnitureCatalog.Get(kind).States[state].Height * S + 0.15f);
            wt.Float(1.5f, Vector3.up * 0.15f);

            if (jam.Count % JamSession.RerollEvery == 0) G.Hud.Toast("LOYALTY REWARD: +1 SKIP", Palette.Warning);
            if (jam.Tier == 3 && jam.Count == 12) G.Hud.Toast("CATALOGUE EXHAUSTED. IMPROVISING.", Palette.Warning, 3f);
            RebuildGhost();
        }

        System.Collections.IEnumerator Pop(FurnitureView v)
        {
            float t = 0;
            while (t < 0.25f && v != null)
            {
                t += Time.deltaTime;
                float k = t / 0.25f;
                v.transform.localScale = Vector3.one * S * (1 + Mathf.Sin(k * Mathf.PI) * 0.08f);
                yield return null;
            }
            if (v != null) v.transform.localScale = Vector3.one * S;
        }

        void UndoLast()
        {
            if (!jam.UndoLast()) return;
            var (view, anchor) = placed[placed.Count - 1];
            placed.RemoveAt(placed.Count - 1);
            if (view != null) Destroy(view.gameObject);
            ReleaseAnchor(anchor);
            Sfx.Play(SfxId.Back);
            ClosePopup();
            RebuildGhost();
        }

        void HandleTap(Vector2 screen)
        {
            var ray = AR.Cam.ScreenPointToRay(screen);
            if (!Physics.Raycast(ray, out var hit, 15f)) return;
            var fv = hit.collider.GetComponentInParent<FurnitureView>();
            if (fv == null || fv == ghost) return;
            int idx = placed.FindIndex(p => p.view == fv);
            if (idx >= 0) OpenPopup(idx);
        }

        void OpenPopup(int idx)
        {
            ClosePopup();
            var (view, anchor) = placed[idx];
            var def = view.Def;
            Sfx.Play(SfxId.Click);
            var card = Card(Ui, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(900, 330), 0.97f);
            popup = card.rectTransform;
            var t = UIKit.Label(popup, def.Name, 38, Palette.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0, 1), new Vector2(36, -24), new Vector2(760, 54), new Vector2(0, 1));
            var info = UIKit.Label(popup, $"{def.Code}  ·  {def.States[view.State].Name}  ·  ANCHORED  ·  “{def.Tagline}”", 24, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(info.rectTransform, new Vector2(0, 1), new Vector2(36, -86), new Vector2(830, 70), new Vector2(0, 1));
            Btn(popup, "×", ClosePopup, new Vector2(1, 1), new Vector2(-50, -50), new Vector2(80, 80), ButtonStyle.Ghost, 40);
            if (def.Transformable)
                Btn(popup, def.VerbFor(view.State), () => TransformPlaced(idx), new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(600, 110), ButtonStyle.Primary, 32);
        }

        void TransformPlaced(int idx)
        {
            var (view, anchor) = placed[idx];
            int next = view.Def.NextState(view.State);
            var info = jam.Placed[idx];
            var pos = anchor.position; float yaw = anchor.rotation.eulerAngles.y;
            var boxes = view.Boxes(next, pos, yaw, S);
            bool ok = true; string why = "";
            if (!info.OnWall)
            {
                samples.Clear();
                foreach (var b in boxes) { b.Corners(cx, cz); for (int i = 0; i < 4; i++) samples.Add(new Vector3(cx[i], pos.y, cz[i])); samples.Add(new Vector3(b.CX, pos.y, b.CZ)); }
                if (AR.FloorSupport(samples, pos.y) < 0.7f) { ok = false; why = "NO FLOOR THERE"; }
                else if (AR.IntersectsWall(boxes, 0.04f, null, out _)) { ok = false; why = "WOULD HIT A WALL"; }
            }
            if (ok && jam.FindCollision(boxes, idx) >= 0) { ok = false; why = "NO CLEARANCE"; }
            if (!ok) { Sfx.Play(SfxId.Invalid); G.Hud.Toast(why, Palette.Invalid); return; }
            view.SetState(next, true);
            bool first = info.State == 0 && next != 0;
            jam.UpdatePlaced(idx, next, boxes);
            if (first) G.Hud.Award("TRANSFORMED +120", Palette.CorporateLight);
            ClosePopup();
        }

        void ClosePopup()
        {
            if (popup != null) Destroy(popup.gameObject);
            popup = null;
        }

        void ShowSummary()
        {
            if (phase != Phase.Play) return;
            phase = Phase.Summary;
            ghost.gameObject.SetActive(false);
            gapLine.enabled = false; gapLabel.gameObject.SetActive(false);
            playUi.gameObject.SetActive(false);
            G.SetCrosshair(false);
            Sfx.Play(SfxId.Complete);
            var rows = new List<(string, string)>
            {
                ("PIECES PLACED", jam.Count.ToString()),
                ("FLOOR CLAIMED", $"{jam.FloorArea:0.00} M²"),
                ("TIGHT PLACEMENTS", jam.TightCount.ToString()),
                ("UNUSUAL PLACEMENTS", jam.UnusualCount.ToString()),
                ("TRANSFORMATIONS", jam.TransformCount.ToString()),
                ("SCORE", jam.Score.ToString("N0")),
            };
            int best = PlayerPrefs.GetInt("jam_best", 0);
            if (jam.Score > best) PlayerPrefs.SetInt("jam_best", jam.Score);
            Report("ROOM FURNISHED", $"BEST {Mathf.Max(best, jam.Score):N0}  ·  EVERY PIECE REMAINS ANCHORED WHERE YOU LEFT IT", rows, JamSession.Rating(jam.Score, jam.Count),
                ("MENU", Quit, ButtonStyle.Secondary),
                ("KEEP GOING", () => { phase = Phase.Play; playUi.gameObject.SetActive(true); G.SetCrosshair(true); }, ButtonStyle.Accent));
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            G?.SetCrosshair(false);
        }
    }
}
