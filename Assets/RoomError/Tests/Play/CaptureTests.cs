using System.Collections;
using System.IO;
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
    /// Renders reference images (no AR feed: a neutral backdrop stands in for the camera image) to Logs/captures,
    /// so models, boards, UI and the ANOMALY environment can be reviewed without a device.
    /// </summary>
    public class CaptureTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/captures"));

        [UnitySetUp]
        public IEnumerator Boot()
        {
            LogAssert.ignoreFailingMessages = true;
            var previous = Game.I;
            SceneManager.LoadScene("Main");
            float t = 0;
            while ((Game.I == null || ReferenceEquals(Game.I, previous) || GameObject.Find("Title") == null) && t < 10) { t += Time.unscaledDeltaTime; yield return null; }
            Directory.CreateDirectory(Dir);
            var cam = Game.I.AR.Cam;
            var tpd = cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            if (tpd) tpd.enabled = false;
            cam.backgroundColor = new Color(0.36f, 0.34f, 0.31f);
            cam.clearFlags = CameraClearFlags.SolidColor;
        }

        static void Shot(string name, bool withUi)
        {
            var cam = Game.I.AR.Cam;
            const int w = 1080, h = 1920;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var canvas = Game.I.Canvas;
            var prevMode = canvas.renderMode;
            if (withUi) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.035f; }
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = null;
            if (withUi) canvas.renderMode = prevMode;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(Dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }

        static void Look(Vector3 from, Vector3 at)
        {
            var t = Game.I.AR.Cam.transform;
            t.position = from;
            t.rotation = Quaternion.LookRotation(at - from);
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) { LogAssert.ignoreFailingMessages = true; yield return null; } }

        [UnityTest]
        public IEnumerator CaptureTitleAndLineup()
        {
            yield return Frames(5);
            Shot("01_title", true);

            // Furniture catalogue lineup at life size, every state.
            Game.I.ShowTitle();
            var title = GameObject.Find("Title"); if (title) title.SetActive(false);
            var root = new GameObject("Lineup").transform;
            float x = 0;
            const float S = FurnitureCatalog.LifeSizeMetresPerUnit;
            foreach (var def in FurnitureCatalog.All.Where(d => d.Mount == Mount.Floor))
            {
                for (int s = 0; s < def.States.Length; s++)
                {
                    var v = FurnitureBuilder.Build(def.Kind, root, s + 3);
                    v.transform.localScale = Vector3.one * S;
                    v.SetState(s, false);
                    float w = def.States[s].Width * S;
                    v.transform.position = new Vector3(x + w * 0.5f, 0, def.States[s].Depth * S * 0.5f);
                    v.transform.rotation = Quaternion.Euler(0, 180, 0);
                    x += w + 0.35f;
                }
            }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(5, 1, 2);
            floor.transform.position = new Vector3(x / 2, 0, 0);
            floor.GetComponent<Renderer>().sharedMaterial = Palette.Lit(new Color(0.62f, 0.6f, 0.56f), 0.1f);
            yield return Frames(3);
            float mid = x / 2;
            for (int i = 0; i < 4; i++)
            {
                float cx = x * (i + 0.5f) / 4f;
                Look(new Vector3(cx, 1.6f, -2.6f), new Vector3(cx, 0.6f, 0.3f));
                yield return Frames(2);
                Shot("02_lineup_" + i, false);
            }
            Object.Destroy(root.gameObject); Object.Destroy(floor);
            Assert.Pass("captured to " + Dir);
        }

        [UnityTest]
        public IEnumerator CaptureRoomfitBoard()
        {
            var level = Levels.All[Levels.All.Length - 1];
            Game.I.StartMode<RoomfitMode>();
            yield return Frames(2);
            Shot("03_roomfit_select", true);
            var mode = Object.FindFirstObjectByType<RoomfitMode>();
            void Set(string f, object v) => mode.GetType().GetField(f, Any).SetValue(mode, v);
            object Call(string m, params object[] a) => mode.GetType().GetMethod(m, Any).Invoke(mode, a);
            var cam = Game.I.AR.Cam.transform;
            cam.position = new Vector3(0, 1.4f, -0.9f);
            cam.rotation = Quaternion.Euler(50, 0, 0);
            var surface = new Vector3(0, 0.75f, 0);
            Set("level", level);
            Call("BeginPosition");
            Set("hasPose", true);
            Set("pose", new Pose(surface, Quaternion.identity));
            var scale = new CanvasScale(level.Width, level.Depth, 0.8f);
            Set("scale", scale);
            var root = (Transform)mode.GetType().GetField("boardRoot", Any).GetValue(mode);
            root.gameObject.SetActive(true);
            root.SetPositionAndRotation(surface, Quaternion.identity);
            root.localScale = Vector3.one * scale.MetresPerUnit;
            Call("ConfirmCanvas");
            yield return Frames(2);
            var session = (RoomfitSession)mode.GetType().GetField("session", Any).GetValue(mode);
            var sol = Solver.Solve(level);
            var used = new bool[level.Pieces.Length];
            int n = 0;
            foreach (var p in sol.Solution)
            {
                int tray = Enumerable.Range(0, used.Length).First(i => !used[i] && level.Pieces[i] == p.Kind);
                used[tray] = true;
                if (++n == sol.Solution.Count) { Set("tray", tray); Call("RebuildGhost"); Set("state", p.State); Set("rot", p.Rotation); break; }
                Set("tray", tray); Call("RebuildGhost"); Set("state", p.State); Set("rot", p.Rotation);
                Set("target", p.Origin); Set("targetValid", true);
                Call("Place");
                yield return new WaitForSeconds(0.32f);
            }
            // Aim the crosshair at the last free spot so the ghost preview shows.
            var last = sol.Solution.Last();
            var board = (BoardView)mode.GetType().GetField("board", Any).GetValue(mode);
            var world = board.transform.TransformPoint(board.CellLocal(last.Origin));
            cam.position = world + new Vector3(0, 0.55f, -0.55f);
            cam.rotation = Quaternion.LookRotation(world - cam.position);
            yield return Frames(20);
            Shot("04_roomfit_play", true);
            Look(surface + new Vector3(0.9f, 0.7f, 0.7f), surface);
            yield return Frames(10);
            Shot("05_roomfit_other_side", false);
            Look(surface + new Vector3(-0.15f, 0.12f, -0.75f), surface + new Vector3(0, 0.05f, 0));
            yield return Frames(5);
            Shot("06_roomfit_crouch", false);
        }

        [UnityTest]
        public IEnumerator CaptureJamHud()
        {
            Game.I.StartMode<JamMode>();
            yield return Frames(2);
            Shot("09_jam_scan", true);
            var mode = Object.FindFirstObjectByType<JamMode>();
            mode.GetType().GetMethod("BeginPlay", Any).Invoke(mode, null);
            var cam = Game.I.AR.Cam.transform;
            cam.position = new Vector3(0, 1.4f, -1.5f); cam.rotation = Quaternion.Euler(35, 0, 0);
            // Show the ghost where the crosshair would land.
            var ghost = (FurnitureView)mode.GetType().GetField("ghost", Any).GetValue(mode);
            yield return Frames(3);
            ghost.gameObject.SetActive(true);
            ghost.transform.position = new Vector3(0, 0, 0.6f);
            ghost.SetGhost(Palette.Ghost(true));
            Shot("10_jam_play", true);
        }

        [UnityTest]
        public IEnumerator CaptureAnomalyEnvironment()
        {
            Game.I.StartMode<AnomalyMode>();
            yield return null;
            var mode = Object.FindFirstObjectByType<AnomalyMode>();
            var cam = Game.I.AR.Cam.transform;
            cam.position = new Vector3(0, 1.45f, 0);
            cam.rotation = Quaternion.identity;
            yield return (IEnumerator)mode.GetType().GetMethod("Setup", Any).Invoke(mode, null);
            var env = Object.FindFirstObjectByType<AnomalyEnvironment>();
            // Furnish manually (no detected floor in the editor).
            var spawn = mode.GetType().GetMethod("Spawn", Any);
            var kinds = new[] { FurnitureKind.Sofa, FurnitureKind.Lamp, FurnitureKind.InfiniteDrawer, FurnitureKind.ChairLadder, FurnitureKind.Plant, FurnitureKind.Table };
            for (int i = 0; i < kinds.Length; i++)
            {
                float a = (i - 2.5f) * 24f;
                var pos = Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 2.2f + (i % 2) * 0.6f);
                pos.y = 0;
                spawn.Invoke(mode, new object[] { kinds[i], new Pose(pos, Quaternion.LookRotation(-new Vector3(pos.x, 0, pos.z))), null, false, -1 });
            }
            for (int r = 2; r <= 5; r++) env.SetRound(r);
            Game.I.Fx.Strangeness = 0.7f;
            yield return new WaitForSeconds(2.5f);
            Look(new Vector3(0, 1.45f, 0), new Vector3(0, 0.6f, 2.2f));
            yield return Frames(5);
            Shot("07_anomaly", true);
            foreach (var r in Object.FindFirstObjectByType<FurnitureView>().GetComponentsInChildren<MeshRenderer>().Take(6))
                Debug.Log($"[CAPTURE] {r.name} mat={r.sharedMaterial.name} col={r.sharedMaterial.GetColor("_BaseColor")} shader={r.sharedMaterial.shader.name}");
            Debug.Log($"[CAPTURE] light={Game.I.MainLight.intensity} {Game.I.MainLight.color} ambient={RenderSettings.ambientMode} {RenderSettings.ambientLight}");
            Game.I.Fx.SetEnabled(false);
            yield return Frames(3);
            Shot("07b_anomaly_nofx", false);
            Game.I.Fx.SetEnabled(true);
            Game.I.Fx.Strangeness = 0.7f;
            var comps = Game.I.Volume.sharedProfile.components;
            foreach (var c in comps)
            {
                foreach (var o in comps) o.active = o == c;
                yield return Frames(3);
                Shot("07c_only_" + c.GetType().Name, false);
            }
            foreach (var o in comps) o.active = true;
            yield return Frames(3);
            Shot("07d_allfx_noui", false);
            Shot("07e_allfx_ui", true);
            Look(new Vector3(0, 1.45f, 0), new Vector3(0, 2.4f, -2f));
            yield return Frames(5);
            Shot("08_anomaly_behind", false);
        }
    }
}
