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
    /// ROOMFIT: a spatial packing puzzle on an anchored, player-sized showroom canvas.
    /// Flow: choose puzzle → find a surface → position and size the canvas → fit everything.
    /// </summary>
    public sealed class RoomfitMode : Mode
    {
        enum Phase { Select, Scan, Position, Play, Complete }
        Phase phase;
        LevelDef level;
        RoomfitSession session;
        CanvasScale scale;
        float longSide = CanvasScale.DefaultCanvasWidth;
        float yawOffset;

        Transform boardAnchor, boardRoot;
        BoardView board;
        bool hasPose;
        Pose pose;
        ARPlane posePlane;

        // play state
        int tray = -1, rot, state;
        FurnitureView ghost;
        readonly Dictionary<int, FurnitureView> views = new Dictionary<int, FurnitureView>();
        Cell? pinned;
        Cell pinCrosshair;
        Cell target;
        bool targetValid, targetOnBoard;
        float twistAcc;
        int selectedPiece;
        bool placingNow;

        // ui
        RectTransform playUi;
        Text scoreText, statusText, trayName, trayInfo, hintText, posReadout;
        Image trayFootprint;
        Button placeBtn, transformBtn, rotateBtn, undoBtn, confirmBtn;
        RectTransform piecePopup;
        RawImage footprintImg;

        protected override bool WantsOcclusion => false; // tiny dioramas on tables: depth noise hurts more than it helps

        protected override void OnBegin()
        {
            ShowSelect();
        }

        void Update()
        {
            switch (phase)
            {
                case Phase.Position: UpdatePosition(); break;
                case Phase.Play: UpdatePlay(); break;
            }
        }

        // ================================================================== level select

        void ShowSelect()
        {
            phase = Phase.Select;
            var bg = UIKit.Panel(Ui, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.93f), "SelectBg");
            UIKit.Stretch(bg.rectTransform, -200, -200, -200, -200);
            TopBar("MODE 01 // SPATIAL PUZZLE", "ROOMFIT", Palette.Corporate);
            var intro = UIKit.Label(Ui, "Choose a showroom brief. All puzzles are available. Furniture scales with the canvas you place.", 30, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(intro.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(980, 90), new Vector2(0.5f, 1));
            for (int i = 0; i < Levels.All.Length; i++)
            {
                var l = Levels.All[i];
                int idx = i;
                var b = UIKit.Button(Ui, "", () => { Destroy(bg.gameObject); BeginLevel(Levels.All[idx]); }, ButtonStyle.Secondary, 10);
                var rt = (RectTransform)b.transform;
                UIKit.Place(rt, new Vector2(0.5f, 1), new Vector2(0, -270 - i * 168), new Vector2(980, 150), new Vector2(0.5f, 1));
                var id = UIKit.Label(rt, l.Id, 30, Palette.Corporate, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.Place(id.rectTransform, new Vector2(0, 0.5f), new Vector2(30, 22), new Vector2(150, 50), new Vector2(0, 0.5f));
                var name = UIKit.Label(rt, l.Name, 40, Palette.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.Place(name.rectTransform, new Vector2(0, 0.5f), new Vector2(170, 22), new Vector2(780, 56), new Vector2(0, 0.5f));
                int best = PlayerPrefs.GetInt("rf_best_" + l.Id, 0);
                string req = l.Required.Count > 0 ? "  ·  CLIENT REQUIREMENTS" : "";
                string bestText = best > 0 ? $"  ·  BEST {best:N0} ({PlayerPrefs.GetString("rf_rating_" + l.Id, "-").Substring(0, 1)})" : "";
                var info = UIKit.Label(rt, $"{l.Width} × {l.Depth} UNITS  ·  {l.Pieces.Length} PIECES{req}{bestText}", 24, Palette.InkSoft, TextAnchor.MiddleLeft);
                info.resizeTextForBestFit = true; info.resizeTextMinSize = 16; info.resizeTextMaxSize = 24; info.verticalOverflow = VerticalWrapMode.Truncate;
                UIKit.Place(info.rectTransform, new Vector2(0, 0.5f), new Vector2(170, -30), new Vector2(790, 40), new Vector2(0, 0.5f));
            }
        }

        void BeginLevel(LevelDef l)
        {
            level = l;
            ClearUi();
            TopBar(l.Id + " // " + (l.Required.Count > 0 ? "CLIENT BRIEF" : "SHOWROOM BRIEF"), l.Name, Palette.Corporate);
            phase = Phase.Scan;
            AR.SetPlaneVisuals(true);
            ARServices.SetGridAlpha(1);
            StartCoroutine(Scan("FIND A SURFACE",
                "Aim at a table or the floor and move the phone slowly until a grid appears. Any flat, textured surface works.",
                () => AR.HorizontalArea / 0.2f, "PLACE CANVAS", BeginPosition,
                () => AR.HorizontalArea > 0 ? $"SURFACE DETECTED: {AR.HorizontalArea:0.00} M²" : "SEARCHING FOR HORIZONTAL SURFACES…"));
        }

        void ClearUi()
        {
            for (int i = Ui.childCount - 1; i >= 0; i--) Destroy(Ui.GetChild(i).gameObject);
        }

        // ================================================================== canvas positioning

        void BeginPosition()
        {
            phase = Phase.Position;
            longSide = Mathf.Clamp(PlayerPrefs.GetFloat("rf_canvas", CanvasScale.DefaultCanvasWidth), CanvasScale.MinLongSide(level.Width, level.Depth), CanvasScale.MaxLongSide(level.Width, level.Depth));
            boardRoot = new GameObject("CanvasRoot").transform;
            boardRoot.SetParent(World, false);
            board = BoardView.Build(level, boardRoot);
            boardRoot.gameObject.SetActive(false);
            G.SetCrosshair(true);
            BuildPositionCard();
        }

        RectTransform positionCard;
        bool moving;

        void BuildPositionCard()
        {
            var card = Card(Ui, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1000, 470));
            positionCard = card.rectTransform;
            card.rectTransform.pivot = new Vector2(0.5f, 0); card.rectTransform.anchoredPosition = new Vector2(0, 40);
            var h = UIKit.Label(card.rectTransform, "POSITION THE CANVAS", 42, Palette.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(h.rectTransform, new Vector2(0, 1), new Vector2(40, -26), new Vector2(920, 56), new Vector2(0, 1));
            var body = UIKit.Label(card.rectTransform, "Aim at the surface. Pinch or use − / + to set the physical size. Twist or ⟲ to rotate. Everything on the canvas scales together.", 28, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(body.rectTransform, new Vector2(0, 1), new Vector2(40, -90), new Vector2(920, 90), new Vector2(0, 1));
            posReadout = UIKit.Label(card.rectTransform, "", 28, Palette.Corporate, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(posReadout.rectTransform, new Vector2(0, 1), new Vector2(40, -190), new Vector2(920, 80), new Vector2(0, 1));
            Btn(card.rectTransform, "−", () => Resize(1 / 1.12f), new Vector2(0, 0), new Vector2(40, 30), new Vector2(160, 110), ButtonStyle.Secondary, 56);
            Btn(card.rectTransform, "+", () => Resize(1.12f), new Vector2(0, 0), new Vector2(220, 30), new Vector2(160, 110), ButtonStyle.Secondary, 56);
            Btn(card.rectTransform, "⟲", () => { yawOffset += 15; Sfx.Play(SfxId.Rotate); }, new Vector2(0, 0), new Vector2(400, 30), new Vector2(160, 110), ButtonStyle.Secondary, 50);
            confirmBtn = Btn(card.rectTransform, "CONFIRM", ConfirmCanvas, new Vector2(1, 0), new Vector2(-40, 30), new Vector2(340, 110), ButtonStyle.Primary, 38);
        }

        bool boardShown;
        float boardYaw;

        void Resize(float k)
        {
            longSide = Mathf.Clamp(longSide * k, CanvasScale.MinLongSide(level.Width, level.Depth), CanvasScale.MaxLongSide(level.Width, level.Depth));
            Sfx.Play(SfxId.Click, 0.6f, 0.8f + longSide * 0.3f);
        }

        void UpdatePosition()
        {
            if (TouchInput.PinchRatio != 1) longSide = Mathf.Clamp(longSide * TouchInput.PinchRatio, CanvasScale.MinLongSide(level.Width, level.Depth), CanvasScale.MaxLongSide(level.Width, level.Depth));
            yawOffset += TouchInput.TwistDegrees;
            scale = new CanvasScale(level.Width, level.Depth, longSide);
            hasPose = AR.RaycastPlane(AR.ScreenCentre, out var raw, out posePlane, true, false) && !AR.Recalibrating;
            boardRoot.gameObject.SetActive(hasPose);
            if (!hasPose) boardShown = false;
            if (hasPose)
            {
                float yawTarget = Quaternion.LookRotation(AR.CameraFlatForward).eulerAngles.y + yawOffset;
                // Glide rather than jump: a canvas that twitches with every raycast is hard to place.
                bool snap = !boardShown || (raw.position - pose.position).magnitude > 0.5f || Mathf.Abs(raw.position.y - pose.position.y) > 0.08f;
                float k = 1 - Mathf.Exp(-Time.deltaTime * 10f);
                var p = snap ? raw.position : Vector3.Lerp(pose.position, raw.position, k);
                p.y = raw.position.y;
                boardYaw = snap ? yawTarget : Mathf.LerpAngle(boardYaw, yawTarget, k);
                pose = new Pose(p, Quaternion.Euler(0, boardYaw, 0));
                boardShown = true;
                boardRoot.SetPositionAndRotation(pose.position, pose.rotation);
                boardRoot.localScale = Vector3.one * scale.MetresPerUnit;
                board.SetPlaque(scale);
            }
            confirmBtn.interactable = hasPose && G.Tracking;
            posReadout.text = $"CANVAS {scale.PhysicalWidth:0.00} × {scale.PhysicalDepth:0.00} M   ·   1 UNIT = {scale.MetresPerUnit * 100:0.0} CM\nFURNITURE AT 1:{scale.LifeSizeRatio:0.0} OF CATALOGUE SIZE" + (hasPose ? "" : "   ·   <color=#E8592B>NO SURFACE UNDER CROSSHAIR</color>");
        }

        void ConfirmCanvas()
        {
            if (!hasPose) return;
            PlayerPrefs.SetFloat("rf_canvas", longSide);
            boardAnchor = Anchor(new Pose(boardRoot.position, boardRoot.rotation));
            boardRoot.SetParent(boardAnchor, true);
            ARServices.SetGridAlpha(0);
            AR.SetBoundaryLines(false);
            Sfx.PlayAt(SfxId.Place, boardRoot.position, 1f, 0.7f);
            G.Hud.Toast("CANVAS ANCHORED. WALK AROUND IT.", Palette.Paper);
            if (positionCard != null) Destroy(positionCard.gameObject);
            if (moving)
            {
                // Same puzzle, same pieces, new place in the room.
                moving = false;
                phase = Phase.Play;
                playUi.gameObject.SetActive(true);
                return;
            }
            BeginPlay();
        }

        /// <summary>
        /// Pick the canvas back up and put it down elsewhere (or re-align it after ARCore lost track),
        /// keeping every placed piece. Resizing is allowed: everything on the canvas scales together.
        /// </summary>
        void MoveCanvas()
        {
            if (phase != Phase.Play || placingNow) return;
            ClosePiecePopup();
            board.HideCells(); board.ShowCursor(null);
            if (ghost != null) ghost.gameObject.SetActive(false);
            boardRoot.SetParent(World, true);
            ReleaseAnchor(boardAnchor);
            boardAnchor = null;
            playUi.gameObject.SetActive(false);
            ARServices.SetGridAlpha(1);
            AR.SetBoundaryLines(true);
            boardShown = false;
            moving = true;
            phase = Phase.Position;
            BuildPositionCard();
            Sfx.Play(SfxId.Whoosh);
        }

        // ================================================================== play

        void BeginPlay()
        {
            phase = Phase.Play;
            ClearUi();
            TopBar(level.Id + " // FIT EVERYTHING", level.Name, Palette.Corporate);
            session = new RoomfitSession(level);
            session.Changed += OnSessionChanged;
            BuildPlayUi();
            SelectTray(0, 0);
            G.Hud.Toast(level.Brief, Palette.Paper, 4.5f);
        }

        void BuildPlayUi()
        {
            playUi = UIKit.Rect(Ui, "PlayUI");
            UIKit.Stretch(playUi);

            scoreText = UIKit.Label(Ui, "", 40, Palette.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(scoreText.rectTransform, new Vector2(1, 1), new Vector2(-30, -65), new Vector2(330, 60), new Vector2(1, 0.5f));

            var statusBg = UIKit.Panel(playUi, new Color(0.14f, 0.15f, 0.18f, 0.7f), "Status");
            UIKit.Strip(statusBg.rectTransform, true, 64, 132);
            statusText = UIKit.Label(statusBg.rectTransform, "", 26, Palette.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(statusText.rectTransform, 20, 0, 20, 0);

            hintText = UIKit.Label(playUi, "", 34, Palette.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            hintText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            UIKit.Place(hintText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(900, 120));

            // Tray card
            var trayCard = Card(playUi, new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(1040, 200));
            trayCard.rectTransform.pivot = new Vector2(0.5f, 0);
            trayCard.rectTransform.anchoredPosition = new Vector2(0, 250);
            Btn(trayCard.rectTransform, "◀", () => CycleTray(-1), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(110, 160), ButtonStyle.Secondary, 44);
            Btn(trayCard.rectTransform, "▶", () => CycleTray(1), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(110, 160), ButtonStyle.Secondary, 44);
            trayName = UIKit.Label(trayCard.rectTransform, "", 34, Palette.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(trayName.rectTransform, new Vector2(0, 1), new Vector2(150, -20), new Vector2(560, 90), new Vector2(0, 1));
            trayInfo = UIKit.Label(trayCard.rectTransform, "", 24, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(trayInfo.rectTransform, new Vector2(0, 1), new Vector2(150, -110), new Vector2(580, 80), new Vector2(0, 1));
            footprintImg = new GameObject("Footprint", typeof(RectTransform)).AddComponent<RawImage>();
            footprintImg.transform.SetParent(trayCard.rectTransform, false);
            UIKit.Place(footprintImg.rectTransform, new Vector2(1, 0.5f), new Vector2(-150, 0), new Vector2(150, 150), new Vector2(1, 0.5f));
            footprintImg.raycastTarget = false;

            // Action row (thumb zone)
            rotateBtn = Btn(playUi, "ROTATE ⟲", RotatePiece, new Vector2(0, 0), new Vector2(40, 120), new Vector2(300, 120), ButtonStyle.Secondary, 34);
            ((RectTransform)rotateBtn.transform).pivot = new Vector2(0, 0.5f);
            transformBtn = Btn(playUi, "TRANSFORM", TransformPiece, new Vector2(0.5f, 0), new Vector2(-5, 120), new Vector2(330, 120), ButtonStyle.Secondary, 30);
            ((RectTransform)transformBtn.transform).pivot = new Vector2(0.5f, 0.5f);
            placeBtn = Btn(playUi, "PLACE", Place, new Vector2(1, 0), new Vector2(-40, 120), new Vector2(330, 120), ButtonStyle.Primary, 44);
            ((RectTransform)placeBtn.transform).pivot = new Vector2(1, 0.5f);

            undoBtn = Btn(playUi, "UNDO", () => { if (session.Undo()) Sfx.Play(SfxId.Back); }, new Vector2(1, 1), new Vector2(-30, -400), new Vector2(200, 80), ButtonStyle.Ghost, 28);
            ((RectTransform)undoBtn.transform).pivot = new Vector2(1, 0.5f);
            var restart = Btn(playUi, "RESTART", RestartPuzzle, new Vector2(1, 1), new Vector2(-30, -490), new Vector2(200, 80), ButtonStyle.Ghost, 28);
            ((RectTransform)restart.transform).pivot = new Vector2(1, 0.5f);
            var move = Btn(playUi, "MOVE CANVAS", MoveCanvas, new Vector2(1, 1), new Vector2(-30, -580), new Vector2(200, 80), ButtonStyle.Ghost, 24);
            ((RectTransform)move.transform).pivot = new Vector2(1, 0.5f);
        }

        void RestartPuzzle()
        {
            if (session == null) return;
            session.Restart();
            foreach (var v in views.Values) if (v != null) Destroy(v.gameObject);
            views.Clear();
            selectedPiece = 0; ClosePiecePopup();
            SelectTray(0, 0);
            Sfx.Play(SfxId.Whoosh);
            G.Hud.Toast("CANVAS CLEARED. EVERYTHING STILL FITS SOMEWHERE.");
        }

        void SelectTray(int index, int dir)
        {
            var remaining = session.RemainingTray().ToList();
            if (remaining.Count == 0) { tray = -1; RebuildGhost(); RefreshTrayCard(); return; }
            if (!remaining.Contains(index))
            {
                // find next remaining in direction
                int n = level.Pieces.Length;
                int step = dir >= 0 ? 1 : -1;
                int i = index;
                for (int k = 0; k < n; k++) { i = (i + step + n) % n; if (remaining.Contains(i)) break; }
                index = i;
            }
            bool changedKind = tray < 0 || level.Pieces[index] != level.Pieces[tray];
            tray = index;
            if (changedKind) state = 0;
            RebuildGhost();
            RefreshTrayCard();
        }

        void CycleTray(int dir)
        {
            if (tray < 0) return;
            var remaining = session.RemainingTray().ToList();
            if (remaining.Count == 0) return;
            int pos = remaining.IndexOf(tray);
            int next = remaining[((pos + dir) % remaining.Count + remaining.Count) % remaining.Count];
            SelectTray(next, dir);
            Sfx.Play(SfxId.Click);
        }

        void RebuildGhost()
        {
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
            if (tray < 0) return;
            ghost = FurnitureBuilder.Build(level.Pieces[tray], board.transform, tray);
            ghost.SetCollidersEnabled(false);
            ghost.SetState(state, false);
            ghost.SetGhost(Palette.Ghost(null));
            ghost.TransformSound = ghost.TransformSound;
        }

        void RefreshTrayCard()
        {
            if (tray < 0)
            {
                trayName.text = session.AllPlaced ? "TRAY EMPTY" : "";
                trayInfo.text = session.AllPlaced && !session.IsComplete ? "Requirements unmet. Tap a piece on the canvas to transform it." : "";
                footprintImg.texture = null; footprintImg.enabled = false;
                transformBtn.interactable = false;
                return;
            }
            var def = FurnitureCatalog.Get(level.Pieces[tray]);
            var st = def.States[state];
            trayName.text = def.Name;
            string req = level.Required.TryGetValue(def.Kind, out var rs) ? $"\n<color=#E8592B>MUST FINISH {def.States[rs].Name}</color>" : "";
            trayInfo.text = $"{def.Code}  ·  {(def.Transformable ? st.Name + "  ·  " : "")}{st.Width}×{st.Depth}  ·  {session.RemainingCount} LEFT{req}";
            footprintImg.enabled = true;
            footprintImg.texture = FootprintTexture(st);
            transformBtn.interactable = def.Transformable;
            UIKit.SetButtonText(transformBtn, def.Transformable ? def.VerbFor(state) : "STATIC");
        }

        static readonly Dictionary<string, Texture2D> footprintCache = new Dictionary<string, Texture2D>();
        static Texture2D FootprintTexture(FurnitureState st)
        {
            string key = st.Name + string.Join(";", st.Cells.Select(c => c.ToString()));
            if (footprintCache.TryGetValue(key, out var t)) return t;
            int n = Mathf.Max(st.Width, st.Depth);
            int px = 12;
            int size = n * px + 2;
            t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var clear = new Color32(0, 0, 0, 0);
            var fill = (Color32)Palette.Corporate;
            var line = (Color32)Palette.Paper;
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            int ox = (n - st.Width) * px / 2, oy = (n - st.Depth) * px / 2;
            foreach (var c in st.Cells)
                for (int y = 0; y < px; y++)
                    for (int x = 0; x < px; x++)
                    {
                        int X = ox + (c.X - st.MinX) * px + x + 1, Y = oy + (c.Y - st.MinY) * px + y + 1;
                        pixels[Y * size + X] = (x == 0 || y == 0) ? line : fill;
                    }
            t.SetPixels32(pixels);
            t.Apply();
            footprintCache[key] = t;
            return t;
        }

        void RotatePiece()
        {
            rot = (rot + 1) % 4;
            Sfx.Play(SfxId.Rotate);
        }

        void TransformPiece()
        {
            if (tray < 0 || ghost == null) return;
            var def = FurnitureCatalog.Get(level.Pieces[tray]);
            if (!def.Transformable) { Sfx.Play(SfxId.Invalid, 0.5f); return; }
            state = def.NextState(state);
            ghost.SetState(state, true);
            RefreshTrayCard();
        }

        void UpdatePlay()
        {
            if (board == null) return;
            var cam = AR.Cam;

            // Aim: the crosshair (your body is the controller); a tap or drag pins the cursor to a cell.
            board.CellUnderRay(cam.ScreenPointToRay(AR.ScreenCentre), out var crossCell, out _);
            if (TouchInput.Tapped && !placingNow)
            {
                var ray = cam.ScreenPointToRay(TouchInput.TapPosition);
                if (Physics.Raycast(ray, out var hit, 20f) && hit.collider.GetComponentInParent<FurnitureView>() is FurnitureView fv && fv != ghost)
                {
                    var id = views.FirstOrDefault(kv => kv.Value == fv).Key;
                    if (id != 0) OpenPiecePopup(id);
                }
                else if (board.CellUnderRay(ray, out var tapCell, out var on) && on)
                {
                    pinned = tapCell; pinCrosshair = crossCell;
                    Sfx.Play(SfxId.Tick, 0.5f);
                }
            }
            if (TouchInput.Dragging && board.CellUnderRay(cam.ScreenPointToRay(TouchInput.DragPosition), out var dragCell, out _))
            {
                pinned = dragCell; pinCrosshair = crossCell;
            }
            if (pinned.HasValue && crossCell != pinCrosshair && !TouchInput.Dragging) pinned = null;
            target = pinned ?? crossCell;

            twistAcc += TouchInput.TwistDegrees;
            if (Mathf.Abs(twistAcc) > 50) { rot = (rot + (twistAcc > 0 ? 1 : 3)) % 4; twistAcc = 0; Sfx.Play(SfxId.Rotate); }

            UpdateGhost();
            UpdateStatus();
            undoBtn.interactable = session.CanUndo;
        }

        void UpdateGhost()
        {
            if (ghost == null || tray < 0)
            {
                board.HideCells(); board.ShowCursor(null);
                placeBtn.interactable = false;
                hintText.text = session.AllPlaced && !session.IsComplete ? string.Join("\n", session.UnmetRequirements()) : "";
                G.SetCrosshair(true);
                return;
            }
            var p = new Placement(level.Pieces[tray], state, rot, target);
            var fail = session.Board.Check(p);
            targetValid = fail == PlaceFail.None;
            targetOnBoard = session.Board.InBounds(target);
            ghost.gameObject.SetActive(targetOnBoard);
            board.ShowCursor(targetOnBoard ? target : (Cell?)null);
            if (targetOnBoard)
            {
                var goal = board.CellLocal(target) + Vector3.up * 0.05f;
                var goalRot = Quaternion.Euler(0, -90 * rot, 0);
                // gentle follow: snappy but not jittery
                ghost.transform.localPosition = Vector3.Lerp(ghost.transform.localPosition, goal, 1 - Mathf.Exp(-Time.deltaTime * 25));
                ghost.transform.localRotation = Quaternion.Slerp(ghost.transform.localRotation, goalRot, 1 - Mathf.Exp(-Time.deltaTime * 20));
                ghost.SetGhost(Palette.Ghost(targetValid));
                board.ShowCells(p.Cells(), targetValid);
            }
            else board.HideCells();

            placeBtn.interactable = targetValid && G.Tracking && !placingNow && !AR.Recalibrating;
            G.SetCrosshair(true, targetValid ? new Color(0.6f, 1f, 0.75f, 0.95f) : targetOnBoard ? new Color(1f, 0.6f, 0.6f, 0.95f) : new Color(1, 1, 1, 0.7f));
            if (!targetOnBoard) hintText.text = "AIM AT THE CANVAS";
            else if (!targetValid) hintText.text = $"<color=#FF8A80>{RoomfitSession.Describe(fail)}</color>";
            else
            {
                var preview = RoomfitScoring.Evaluate(session.Board, p, 0);
                hintText.text = preview.Perfect || preview.Tight || preview.TransformFit
                    ? $"<color=#B9F6CA>{string.Join("  ·  ", preview.Labels)}</color>" : "<color=#B9F6CA>FITS</color>";
            }
        }

        void UpdateStatus()
        {
            scoreText.text = session.Score.ToString("N0");
            int placed = level.Pieces.Length - session.RemainingCount;
            string req = level.Required.Count > 0
                ? "  ·  REQ " + (session.UnmetRequirements().Any() ? "<color=#FFB199>PENDING</color>" : "<color=#B9F6CA>MET</color>")
                : "";
            statusText.text = $"PLACED {placed}/{level.Pieces.Length}  ·  SPACE USED {session.SpaceUsed * 100:0}%{req}  ·  1 UNIT = {scale.MetresPerUnit * 100:0.0} CM";
        }

        void Place()
        {
            if (tray < 0 || !targetValid || placingNow) return;
            var r = session.TryPlace(tray, state, rot, target);
            if (!r.Ok) { Sfx.Play(SfxId.Invalid); G.Hud.Toast(r.Reason, Palette.Invalid); return; }
            Celebrate(r.Award, views[r.Piece.Id]);
            SelectTray(tray, 1);
            if (session.IsComplete) StartCoroutine(Complete());
            else if (session.AllPlaced) G.Hud.Toast("ALL PIECES PLACED — " + string.Join(", ", session.UnmetRequirements()), Palette.Warning, 4f);
        }

        void Celebrate(FitAward award, FurnitureView view)
        {
            var pos = view != null ? view.transform.position : boardRoot.position;
            if (award.Perfect) Sfx.PlayAt(SfxId.Perfect, pos);
            else if (award.Tight || award.TransformFit) Sfx.PlayAt(SfxId.Tight, pos);
            for (int i = 0; i < award.Labels.Count; i++)
            {
                var l = award.Labels[i];
                var col = l.StartsWith("PERFECT") ? Palette.Warning : l.StartsWith("TRANSFORM") ? Palette.CorporateLight : l.StartsWith("TIGHT") ? Palette.Valid : Palette.Paper;
                G.Hud.Award(l, col, -i * 80);
                if (view != null)
                {
                    var wt = WorldText.Create(board.transform, l, 0.7f, col, null, 8);
                    wt.transform.localPosition = view.transform.localPosition + Vector3.up * (view.Def.States[view.State].Height + 1 + i * 0.9f);
                    wt.Float(1.4f, Vector3.up * scale.MetresPerUnit * 1.2f);
                }
            }
        }

        void OnSessionChanged(RoomfitEvent e)
        {
            switch (e.Type)
            {
                case RoomfitEventType.Added:
                {
                    var v = FurnitureBuilder.Build(e.Piece.Placement.Kind, board.transform, e.Piece.TrayIndex);
                    v.Id = e.Id;
                    v.SetState(e.Piece.Placement.State, false);
                    v.transform.localPosition = board.CellLocal(e.Piece.Placement.Origin);
                    v.transform.localRotation = Quaternion.Euler(0, -90 * e.Piece.Placement.Rotation, 0);
                    views[e.Id] = v;
                    StartCoroutine(Drop(v));
                    break;
                }
                case RoomfitEventType.Removed:
                    if (views.TryGetValue(e.Id, out var rv)) { StartCoroutine(Vanish(rv)); views.Remove(e.Id); }
                    if (selectedPiece == e.Id) ClosePiecePopup();
                    if (tray < 0) SelectTray(e.Piece?.TrayIndex ?? 0, 1);
                    else RefreshTrayCard();
                    break;
                case RoomfitEventType.Changed:
                    if (views.TryGetValue(e.Id, out var cv)) cv.SetState(e.Piece.Placement.State, true);
                    break;
            }
        }

        IEnumerator Drop(FurnitureView v)
        {
            placingNow = true;
            var end = v.transform.localPosition;
            float t = 0;
            Sfx.PlayAt(SfxId.Place, v.transform.position, 0.9f, Random.Range(0.92f, 1.08f));
            while (t < 0.28f && v != null)
            {
                t += Time.deltaTime;
                float k = t / 0.28f;
                float y = (1 - k * k) * 1.4f;
                v.transform.localPosition = end + Vector3.up * y;
                v.transform.localScale = new Vector3(1, 1 + Mathf.Sin(k * Mathf.PI) * 0.05f, 1);
                yield return null;
            }
            if (v != null) { v.transform.localPosition = end; v.transform.localScale = Vector3.one; }
            placingNow = false;
        }

        IEnumerator Vanish(FurnitureView v)
        {
            float t = 0;
            while (t < 0.18f && v != null)
            {
                t += Time.deltaTime;
                v.transform.localScale = Vector3.one * Mathf.Max(0.01f, 1 - t / 0.18f);
                yield return null;
            }
            if (v != null) Destroy(v.gameObject);
        }

        // ------------------------------------------------------------------ placed-piece actions

        void OpenPiecePopup(int id)
        {
            ClosePiecePopup();
            var piece = session.Board.Get(id);
            if (piece == null) return;
            selectedPiece = id;
            var def = piece.Placement.Def;
            Sfx.Play(SfxId.Click);
            var card = Card(Ui, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(900, 330), 0.97f);
            piecePopup = card.rectTransform;
            var t = UIKit.Label(card.rectTransform, def.Name, 38, Palette.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0, 1), new Vector2(36, -24), new Vector2(760, 54), new Vector2(0, 1));
            var info = UIKit.Label(card.rectTransform, $"{def.Code}  ·  {def.States[piece.Placement.State].Name}  ·  “{def.Tagline}”", 24, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(info.rectTransform, new Vector2(0, 1), new Vector2(36, -86), new Vector2(830, 70), new Vector2(0, 1));
            Btn(card.rectTransform, "×", ClosePiecePopup, new Vector2(1, 1), new Vector2(-50, -50), new Vector2(80, 80), ButtonStyle.Ghost, 40);
            if (def.Transformable)
            {
                var tb = Btn(card.rectTransform, def.VerbFor(piece.Placement.State), () =>
                {
                    var r = session.TryTransform(id);
                    if (!r.Ok) { Sfx.Play(SfxId.Invalid); G.Hud.Toast(r.Reason, Palette.Invalid); return; }
                    Celebrate(r.Award, views.TryGetValue(id, out var v) ? v : null);
                    ClosePiecePopup();
                    if (session.IsComplete) StartCoroutine(Complete());
                }, new Vector2(0, 0), new Vector2(36 + 200, 80), new Vector2(400, 110), ButtonStyle.Primary, 32);
            }
            Btn(card.rectTransform, "PICK UP", () =>
            {
                session.PickUp(id);
                Sfx.Play(SfxId.Whoosh);
                ClosePiecePopup();
                SelectTray(piece.TrayIndex, 1);
            }, new Vector2(1, 0), new Vector2(-36 - 200, 80), new Vector2(400, 110), ButtonStyle.Secondary, 32);
        }

        void ClosePiecePopup()
        {
            if (piecePopup != null) Destroy(piecePopup.gameObject);
            piecePopup = null;
            selectedPiece = 0;
        }

        // ------------------------------------------------------------------ completion

        IEnumerator Complete()
        {
            phase = Phase.Complete;
            if (ghost != null) ghost.gameObject.SetActive(false);
            board.HideCells(); board.ShowCursor(null);
            G.SetCrosshair(false);
            playUi.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.9f);
            Sfx.PlayAt(SfxId.Complete, boardRoot.position);
            Confetti.Burst(board.transform, new Vector3(0, level.Depth * 0.3f + 3, 0), level.Width * 0.6f);
            var s = session.Summary();
            int best = PlayerPrefs.GetInt("rf_best_" + level.Id, 0);
            if (s.Score > best) { PlayerPrefs.SetInt("rf_best_" + level.Id, s.Score); PlayerPrefs.SetString("rf_rating_" + level.Id, s.Rating); }
            yield return new WaitForSeconds(0.6f);
            int idx = System.Array.IndexOf(Levels.All, level);
            var next = idx + 1 < Levels.All.Length ? Levels.All[idx + 1] : null;
            var rows = new List<(string, string)>
            {
                ("SPACE USED", $"{s.SpaceUsed * 100:0}%"),
                ("TIGHT FITS", s.TightFits.ToString()),
                ("PERFECT FITS", s.PerfectFits.ToString()),
                ("TRANSFORM FITS", s.TransformFits.ToString()),
                ("UNDOS", session.Undos.ToString()),
                ("SCORE", s.Score.ToString("N0") + (s.Score > best ? "  ★" : "")),
            };
            var buttons = new List<(string, System.Action, ButtonStyle)>
            {
                ("MENU", Quit, ButtonStyle.Secondary),
                ("RETRY", () => RestartOnSameCanvas(level), ButtonStyle.Secondary),
            };
            if (next != null) buttons.Add(("NEXT", () => RestartOnSameCanvas(next), ButtonStyle.Primary));
            Report("ROOM COMPLETE", $"{level.Id} · {level.Name} · EVERYTHING FITS", rows, "RATING  " + s.Rating, buttons.ToArray());
        }

        /// <summary>Keep the anchored canvas position for the next puzzle; re-confirming size is optional via RESTART.</summary>
        void RestartOnSameCanvas(LevelDef l)
        {
            var oldPose = new Pose(boardRoot.position, boardRoot.rotation);
            foreach (var v in views.Values) if (v != null) Destroy(v.gameObject);
            views.Clear();
            if (ghost != null) Destroy(ghost.gameObject);
            Destroy(boardRoot.gameObject);
            ReleaseAnchor(boardAnchor);
            level = l;
            tray = -1; rot = 0; state = 0;
            boardRoot = new GameObject("CanvasRoot").transform;
            boardRoot.SetParent(World, false);
            board = BoardView.Build(level, boardRoot);
            scale = new CanvasScale(level.Width, level.Depth, Mathf.Clamp(longSide, CanvasScale.MinLongSide(l.Width, l.Depth), CanvasScale.MaxLongSide(l.Width, l.Depth)));
            longSide = scale.PhysicalLongSide;
            boardRoot.SetPositionAndRotation(oldPose.position, oldPose.rotation);
            boardRoot.localScale = Vector3.one * scale.MetresPerUnit;
            board.SetPlaque(scale);
            boardAnchor = Anchor(oldPose);
            boardRoot.SetParent(boardAnchor, true);
            BeginPlay();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            G?.SetCrosshair(false);
        }
    }

    /// <summary>Paper confetti, in board units. Corporate celebration, nothing more.</summary>
    public sealed class Confetti : MonoBehaviour
    {
        struct Bit { public Transform t; public Vector3 v; public Vector3 spin; }
        readonly List<Bit> bits = new List<Bit>();
        float age;

        public static void Burst(Transform parent, Vector3 localPos, float spread)
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var c = go.AddComponent<Confetti>();
            var colors = new[] { Palette.Corporate, Palette.Accent, Palette.Paper, Palette.Warning, Palette.Valid };
            for (int i = 0; i < 60; i++)
            {
                var q = new GameObject("Bit");
                q.transform.SetParent(go.transform, false);
                q.AddComponent<MeshFilter>().sharedMesh = MeshKit.Quad;
                var r = q.AddComponent<MeshRenderer>();
                r.sharedMaterial = Palette.Unlit(colors[i % colors.Length]);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                q.transform.localScale = new Vector3(0.25f, 1, 0.4f);
                c.bits.Add(new Bit { t = q.transform, v = new Vector3(Random.Range(-1f, 1f) * spread, Random.Range(2f, 6f), Random.Range(-1f, 1f) * spread), spin = Random.insideUnitSphere * 720 });
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            for (int i = 0; i < bits.Count; i++)
            {
                var b = bits[i];
                b.v += Vector3.down * 9f * Time.deltaTime;
                b.v *= 1 - Time.deltaTime * 1.6f;
                b.t.localPosition += b.v * Time.deltaTime;
                b.t.localRotation *= Quaternion.Euler(b.spin * Time.deltaTime);
                if (b.t.localPosition.y + transform.localPosition.y < 0.05f) { var p = b.t.localPosition; p.y = 0.05f - transform.localPosition.y; b.t.localPosition = p; b.v = Vector3.zero; b.spin = Vector3.zero; }
                bits[i] = b;
            }
            if (age > 6f) Destroy(gameObject);
        }
    }
}
