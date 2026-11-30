using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RoomError.Logic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RoomError.Tests.Play
{
    /// <summary>
    /// Boots the real game scene in the editor (no AR device) and drives the modes through their code paths.
    /// AR-dependent steps (plane raycasts) are bypassed by invoking the mode's own methods with a fixed pose,
    /// so these tests cover everything except the physical tracking itself.
    /// </summary>
    public class SmokeTests
    {
        readonly List<string> errors = new List<string>();
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            if (stack.Contains("RoomError") || condition.Contains("RoomError")) errors.Add(condition + "\n" + stack);
        }

        [UnitySetUp]
        public IEnumerator Boot()
        {
            LogAssert.ignoreFailingMessages = true;
            errors.Clear();
            Application.logMessageReceived += OnLog;
            var previous = Game.I;
            SceneManager.LoadScene("Main");
            float t = 0;
            // Wait for the NEW scene's Game and its own title screen (not the previous test's).
            while ((Game.I == null || ReferenceEquals(Game.I, previous) || GameObject.Find("Title") == null) && t < 10) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(Game.I, "Game booted");
            Assert.IsNotNull(GameObject.Find("Title"), "Title screen shown");
        }

        [UnityTearDown]
        public IEnumerator Teardown()
        {
            LogAssert.ignoreFailingMessages = true; // engine/environment noise is filtered; game errors are asserted explicitly
            Application.logMessageReceived -= OnLog;
            yield return null;
        }

        static object Call(object o, string method, params object[] args) => o.GetType().GetMethod(method, Any).Invoke(o, args);
        static void Set(object o, string field, object value) => o.GetType().GetField(field, Any).SetValue(o, value);
        static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, Any).GetValue(o);

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) { LogAssert.ignoreFailingMessages = true; yield return null; } }

        [UnityTest]
        public IEnumerator EveryModeOpensAndReturnsToTitle()
        {
            Game.I.StartMode<RoomfitMode>(); yield return Frames(20);
            Game.I.ShowTitle(); yield return Frames(5);
            Game.I.StartMode<JamMode>(); yield return Frames(20);
            Game.I.ShowTitle(); yield return Frames(5);
            Game.I.StartMode<AnomalyMode>(); yield return Frames(20);
            Game.I.ShowTitle(); yield return Frames(5);
            Assert.IsEmpty(errors, string.Join("\n---\n", errors));
        }

        [UnityTest]
        public IEnumerator RoomfitOrientationDayPlaysToCompletion() => PlayLevel(Levels.All[0]);

        [UnityTest]
        public IEnumerator RoomfitFinalShowroomPlaysToCompletion() => PlayLevel(Levels.All[Levels.All.Length - 1]);

        IEnumerator PlayLevel(LevelDef level)
        {
            Game.I.StartMode<RoomfitMode>();
            yield return null;
            var mode = Object.FindFirstObjectByType<RoomfitMode>();
            Set(mode, "level", level);
            Call(mode, "BeginPosition");
            // Pretend the crosshair found a surface 80 cm in front of the camera.
            var cam = Game.I.AR.Cam.transform;
            Set(mode, "hasPose", true);
            Set(mode, "pose", new Pose(cam.position + cam.forward * 0.8f + Vector3.down * 0.4f, Quaternion.identity));
            Set(mode, "scale", new CanvasScale(level.Width, level.Depth, 0.6f));
            var root = Get<Transform>(mode, "boardRoot");
            root.gameObject.SetActive(true);
            root.position = cam.position + cam.forward * 0.8f + Vector3.down * 0.4f;
            root.localScale = Vector3.one * new CanvasScale(level.Width, level.Depth, 0.6f).MetresPerUnit;
            Call(mode, "ConfirmCanvas");
            yield return Frames(3);

            var session = Get<RoomfitSession>(mode, "session");
            Assert.IsNotNull(session, "puzzle started");
            var sol = Solver.Solve(level);
            Assert.IsTrue(sol.Solved, "solvable");
            var used = new bool[level.Pieces.Length];
            foreach (var p in sol.Solution)
            {
                int tray = Enumerable.Range(0, used.Length).First(i => !used[i] && level.Pieces[i] == p.Kind);
                used[tray] = true;
                Set(mode, "tray", tray);
                Call(mode, "RebuildGhost");
                Set(mode, "state", p.State);
                Set(mode, "rot", p.Rotation);
                Set(mode, "target", p.Origin);
                Set(mode, "targetValid", true);
                Call(mode, "Place");
                Assert.IsTrue(session.IsTrayUsed(tray), $"placed {p.Kind} at {p.Origin}");
                yield return new WaitForSeconds(0.35f);
            }
            Assert.IsTrue(session.IsComplete, "puzzle complete");
            // Exercise undo/restart paths on a fresh session after completion UI appears.
            float t = 0;
            while (GameObject.Find("Report") == null && t < 5) { t += Time.deltaTime; yield return null; }
            Assert.IsNotNull(GameObject.Find("Report"), "ROOM COMPLETE report shown");
            var views = Get<Dictionary<int, FurnitureView>>(mode, "views");
            Assert.AreEqual(level.Pieces.Length, views.Count, "one view per piece");
            foreach (var kv in views)
            {
                var piece = session.Board.Get(kv.Key);
                Assert.AreEqual(piece.Placement.State, kv.Value.State, "view state matches rules for " + piece.Placement.Kind);
            }
            Assert.IsEmpty(errors, string.Join("\n---\n", errors));
            Game.I.ShowTitle();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RoomfitUndoPickUpAndTransformInPlace()
        {
            var level = Levels.All.First(l => l.Id == "RF-04");
            Game.I.StartMode<RoomfitMode>();
            yield return null;
            var mode = Object.FindFirstObjectByType<RoomfitMode>();
            Set(mode, "level", level);
            Call(mode, "BeginPosition");
            var cam = Game.I.AR.Cam.transform;
            Set(mode, "hasPose", true);
            Set(mode, "pose", new Pose(cam.position + cam.forward, Quaternion.identity));
            Set(mode, "scale", new CanvasScale(level.Width, level.Depth, 0.6f));
            Call(mode, "ConfirmCanvas");
            yield return null;
            var session = Get<RoomfitSession>(mode, "session");
            var sol = Solver.Solve(level);
            var bed = sol.Solution.First(p => p.Kind == FurnitureKind.MurphyBed);
            int tray = System.Array.IndexOf(level.Pieces, FurnitureKind.MurphyBed);
            Set(mode, "tray", tray); Call(mode, "RebuildGhost");
            Set(mode, "state", 0); Set(mode, "rot", bed.Rotation); Set(mode, "target", bed.Origin); Set(mode, "targetValid", true);
            Call(mode, "Place");
            yield return new WaitForSeconds(0.4f);
            var placed = session.Board.Pieces.First();
            Call(mode, "OpenPiecePopup", placed.Id);
            Assert.IsTrue(session.TryTransform(placed.Id).Ok, "deploy bed in place");
            yield return new WaitForSeconds(1.8f); // let the hydraulic animation run
            var view = Get<Dictionary<int, FurnitureView>>(mode, "views")[placed.Id];
            Assert.AreEqual(1, view.State, "bed view deployed");
            Assert.IsTrue(session.Undo(), "undo deploy");
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0, view.State, "bed view stowed after undo");
            Assert.IsTrue(session.PickUp(placed.Id), "pick up");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0, Get<Dictionary<int, FurnitureView>>(mode, "views").Count, "view removed");
            Assert.IsTrue(session.Undo(), "undo pick up");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(1, Get<Dictionary<int, FurnitureView>>(mode, "views").Count, "view restored");
            Call(mode, "RestartPuzzle");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0, session.Board.PieceCount, "restart clears");
            Assert.IsEmpty(errors, string.Join("\n---\n", errors));
        }

        [UnityTest]
        public IEnumerator RoomfitMoveCanvasKeepsProgress()
        {
            var level = Levels.All[0];
            Game.I.StartMode<RoomfitMode>();
            yield return null;
            var mode = Object.FindFirstObjectByType<RoomfitMode>();
            Set(mode, "level", level);
            Call(mode, "BeginPosition");
            var cam = Game.I.AR.Cam.transform;
            Set(mode, "hasPose", true);
            Set(mode, "scale", new CanvasScale(level.Width, level.Depth, 0.6f));
            Call(mode, "ConfirmCanvas");
            yield return null;
            var session = Get<RoomfitSession>(mode, "session");
            var sol = Solver.Solve(level);
            var first = sol.Solution[0];
            int tray = System.Array.IndexOf(level.Pieces, first.Kind);
            Set(mode, "tray", tray); Call(mode, "RebuildGhost");
            Set(mode, "state", first.State); Set(mode, "rot", first.Rotation); Set(mode, "target", first.Origin); Set(mode, "targetValid", true);
            Call(mode, "Place");
            yield return new WaitForSeconds(0.4f);
            Call(mode, "MoveCanvas");
            yield return null;
            var root = Get<Transform>(mode, "boardRoot");
            root.position += new Vector3(0.7f, 0, 0.3f);
            Set(mode, "hasPose", true);
            Call(mode, "ConfirmCanvas");
            yield return Frames(3);
            Assert.AreEqual(1, session.Board.PieceCount, "piece kept");
            Assert.AreSame(session, Get<RoomfitSession>(mode, "session"), "same puzzle session");
            var view = Get<Dictionary<int, FurnitureView>>(mode, "views").Values.First();
            Assert.IsTrue(view != null && view.transform.IsChildOf(root), "furniture moved with the canvas");
            Assert.IsEmpty(errors, string.Join("\n---\n", errors));
        }

        [UnityTest]
        public IEnumerator JamAndAnomalyBuildTheirPlayStateWithoutAR()
        {
            Game.I.StartMode<JamMode>();
            yield return null;
            var jam = Object.FindFirstObjectByType<JamMode>();
            Call(jam, "BeginPlay");
            yield return Frames(10);
            Call(jam, "Reroll");
            Call(jam, "TransformGhost");
            yield return Frames(10);
            Call(jam, "ShowSummary");
            yield return Frames(5);
            Assert.IsNotNull(GameObject.Find("Report"), "jam summary shown");

            Game.I.StartMode<AnomalyMode>();
            yield return null;
            var an = Object.FindFirstObjectByType<AnomalyMode>();
            yield return (IEnumerator)Call(an, "Setup");
            var env = Object.FindFirstObjectByType<AnomalyEnvironment>();
            Assert.IsNotNull(env, "environment built");
            for (int r = 2; r <= 6; r++) { env.SetRound(r); yield return null; }
            env.SetBlackout(true); yield return Frames(3); env.SetBlackout(false);
            yield return Frames(10);
            Game.I.ShowTitle();
            yield return Frames(3);
            Assert.IsEmpty(errors, string.Join("\n---\n", errors));
        }
    }
}
