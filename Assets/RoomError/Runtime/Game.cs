using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace RoomError
{
    /// <summary>
    /// Boot, AR availability, camera permission, title screen and mode switching.
    /// The AR session runs from launch so the room is already being scanned while the player reads the menu.
    /// </summary>
    public sealed class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public const string Version = "4.0.2";

        public ARServices AR;
        public LightEstimator LightEstimator;
        public Light MainLight;
        public Volume Volume;

        public Canvas Canvas { get; private set; }
        public RectTransform Safe { get; private set; }
        public Hud Hud { get; private set; }
        public PostFX Fx { get; private set; }
        public bool OcclusionAllowed { get; private set; } = true;

        RectTransform screen;
        Mode mode;
        Image trackingBanner, blackout, crosshair;
        Text trackingText;
        float blackoutAlpha;
        GameObject permissionPanel;

        void Awake()
        {
            I = this;
            DeviceLog.Start();
            // ARCore delivers camera frames and poses at 30 Hz; rendering faster adds load without new poses
            // and steals CPU/GPU time from tracking.
            Application.targetFrameRate = 30;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;
            Palette.Init();
            Sfx.Init(transform);
            TouchInput.Enable();
            ARServices.SetGridAlpha(1);
            // Off by default: on some phones the extra depth processing destabilises tracking. Opt in on the title screen.
            OcclusionAllowed = PlayerPrefs.GetInt("re_occlusion_v2", 0) == 1;

            Canvas = UIKit.MakeCanvas("ROOM//ERROR UI", 10);
            Safe = UIKit.SafeArea(Canvas.transform);

            crosshair = UIKit.Panel(Canvas.transform, Color.white, "Crosshair");
            crosshair.sprite = Sprites.Crosshair;
            crosshair.raycastTarget = false;
            UIKit.Place(crosshair.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90, 90));
            crosshair.gameObject.SetActive(false);

            Hud = Hud.Create(Safe);

            trackingBanner = UIKit.Panel(Safe, new Color(0.91f, 0.35f, 0.17f, 0.95f), "TrackingBanner");
            UIKit.Strip(trackingBanner.rectTransform, true, 110, 150, 30);
            trackingBanner.raycastTarget = false;
            trackingText = UIKit.Label(trackingBanner.rectTransform, "", 30, Palette.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(trackingText.rectTransform, 20, 0, 20, 0);
            trackingBanner.gameObject.SetActive(false);

            blackout = UIKit.Panel(Canvas.transform, Color.black, "Blackout");
            UIKit.Stretch(blackout.rectTransform);
            blackout.raycastTarget = false;
            blackout.color = new Color(0, 0, 0, 0);

            Fx = new PostFX(Volume, AR.Cam);
        }

        IEnumerator Start()
        {
            ShowBootScreen();
            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
                yield return ARSession.CheckAvailability();

            if (ARSession.state == ARSessionState.Unsupported && !Application.isEditor)
            {
                ShowFatal("THIS DEVICE IS NOT ON THE APPROVED FURNISHING LIST",
                    "ROOM//ERROR needs Google Play Services for AR (ARCore). This phone does not report ARCore support.\n\nEverything fits somewhere. Just not here.");
                yield break;
            }
            yield return new WaitForSeconds(0.6f);
            if (mode == null) ShowTitle(); // never yank the player out of a mode they already entered
            StartCoroutine(WatchCameraPermission());
        }

        IEnumerator WatchCameraPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            yield return new WaitForSeconds(2.5f);
            while (true)
            {
                bool ok = Permission.HasUserAuthorizedPermission(Permission.Camera);
                if (!ok && permissionPanel == null) ShowPermissionPanel();
                if (ok && permissionPanel != null) { Destroy(permissionPanel); permissionPanel = null; }
                yield return new WaitForSeconds(1f);
            }
#else
            yield break;
#endif
        }

        void ShowPermissionPanel()
        {
            var p = UIKit.Panel(Canvas.transform, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.98f), "Permission");
            UIKit.Stretch(p.rectTransform);
            permissionPanel = p.gameObject;
            var t = UIKit.Label(p.rectTransform, "CAMERA ACCESS REQUIRED\n\n<size=34>ROOM//ERROR uses the camera to see your room. Nothing is recorded or uploaded.\n\nIf you denied the request, enable Camera for ROOM//ERROR in Android Settings > Apps.</size>", 54, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(900, 800));
            var b = UIKit.Button(p.rectTransform, "GRANT CAMERA ACCESS", () =>
            {
#if UNITY_ANDROID
                Permission.RequestUserPermission(Permission.Camera);
#endif
            }, ButtonStyle.Primary, 40);
            UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(760, 140));
        }

        float fpsTimer; int fpsFrames; float worstFrame;

        void Update()
        {
            fpsTimer += Time.unscaledDeltaTime; fpsFrames++;
            worstFrame = Mathf.Max(worstFrame, Time.unscaledDeltaTime);
            if (fpsTimer >= 10f)
            {
                DeviceLog.Info($"perf fps={fpsFrames / fpsTimer:0.0} worst={worstFrame * 1000:0}ms mode={(mode != null ? mode.GetType().Name : "Title")} tracking={ARServices.IsTracking} recal={AR.RecalibrationCount} anchorsLost={AnchorFollower.LostCount} planes={AR.PlaneCount} floor={AR.HorizontalArea:0.0}m2 walls={AR.VerticalArea:0.0}m2 occlusion={AR.OcclusionSupported}");
                fpsTimer = 0; fpsFrames = 0; worstFrame = 0;
            }
            TouchInput.Tick();
            bool lost = AR.EverTracked && !ARServices.IsTracking;
            bool banner = lost || AR.Recalibrating || AR.AnchorsLost;
            if (trackingBanner.gameObject.activeSelf != banner) trackingBanner.gameObject.SetActive(banner);
            if (lost) trackingText.text = ARServices.TrackingMessage();
            else if (AR.AnchorsLost) trackingText.text = "RECOGNISING THE ROOM. POINT AT WHERE YOU PLACED THINGS.";
            else if (banner) trackingText.text = "RECALIBRATING THE ROOM. HOLD STILL AND POINT AT TEXTURED SURFACES.";
            Fx.Tick(Time.deltaTime);
            var c = blackout.color;
            c.a = Mathf.MoveTowards(c.a, blackoutAlpha, Time.deltaTime * 6f);
            blackout.color = c;
            blackout.raycastTarget = c.a > 0.5f;
        }

        public bool Tracking => ARServices.IsTracking || Application.isEditor;

        public void SetCrosshair(bool on, Color? tint = null)
        {
            crosshair.gameObject.SetActive(on);
            crosshair.color = tint ?? new Color(1, 1, 1, 0.9f);
        }

        public void SetBlackout(float alpha) => blackoutAlpha = alpha;

        public void SetOcclusionAllowed(bool on)
        {
            OcclusionAllowed = on;
            PlayerPrefs.SetInt("re_occlusion_v2", on ? 1 : 0);
            if (mode != null) mode.ApplyOcclusion();
        }

        // ------------------------------------------------------------------ screens

        public RectTransform NewScreen(string name)
        {
            if (screen != null) Destroy(screen.gameObject);
            screen = UIKit.Rect(Safe, name);
            UIKit.Stretch(screen);
            screen.SetSiblingIndex(0);
            return screen;
        }

        void ShowBootScreen()
        {
            var s = NewScreen("Boot");
            var bg = UIKit.Panel(s, Palette.Paper);
            UIKit.Stretch(bg.rectTransform, -200, -200, -200, -200);
            var logo = Logo(s, 120);
            UIKit.Place(logo.rectTransform, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(1000, 160));
            var sub = UIKit.Label(s, "INITIALISING SPATIAL FURNISHING SYSTEM…", 30, Palette.InkSoft, TextAnchor.MiddleCenter);
            UIKit.Place(sub.rectTransform, new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(1000, 60));
        }

        void ShowFatal(string title, string body)
        {
            var s = NewScreen("Fatal");
            var bg = UIKit.Panel(s, Palette.Paper);
            UIKit.Stretch(bg.rectTransform, -200, -200, -200, -200);
            var t = UIKit.Label(s, title, 50, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(960, 220));
            var b = UIKit.Label(s, body, 34, Palette.Ink, TextAnchor.UpperCenter);
            UIKit.Place(b.rectTransform, new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(900, 500));
        }

        public static Text Logo(Transform parent, int size)
        {
            var t = UIKit.Label(parent, "ROOM<color=#E8592B>//</color>ERROR", size, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            return t;
        }

        public void ShowTitle()
        {
            if (mode != null) { Destroy(mode.gameObject); mode = null; }
            SetCrosshair(false);
            SetBlackout(0);
            Fx.SetEnabled(false);
            AR.SetOcclusion(false);
            AR.SetPlaneVisuals(true);
            ARServices.SetGridAlpha(0.6f);
            Sfx.Music(0.35f);
            Sfx.MusicPitch(1);
            Sfx.Drone(0);

            var s = NewScreen("Title");
            var bg = UIKit.Panel(s, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.9f), "Backdrop");
            UIKit.Stretch(bg.rectTransform, -200, -200, -200, -200);

            var header = UIKit.Panel(s, Palette.Corporate, "HeaderBar");
            UIKit.Strip(header.rectTransform, true, 14, 0);
            var code = UIKit.Label(s, "RE-SYS-" + Version + "  //  CATALOGUE EDITION", 24, Palette.InkSoft, TextAnchor.MiddleLeft);
            UIKit.Strip(code.rectTransform, true, 50, 40, 60);

            var logo = Logo(s, 132);
            UIKit.Place(logo.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1060, 170), new Vector2(0.5f, 1));
            var sub = UIKit.Label(s, "SPATIAL FURNISHING SYSTEM", 36, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(1000, 60), new Vector2(0.5f, 1));
            var glitch = sub.gameObject.AddComponent<GlitchText>();
            glitch.Amount = 0.15f; glitch.Rate = 0.02f;
            var tag = UIKit.Label(s, "“Everything fits somewhere.”", 34, Palette.InkSoft, TextAnchor.MiddleCenter, FontStyle.Italic);
            UIKit.Place(tag.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -380), new Vector2(1000, 60), new Vector2(0.5f, 1));

            ModeCard(s, 0, "MODE 01", "ROOMFIT", "SPATIAL PUZZLE", "Pack a miniature showroom canvas. Walk around it. Fit everything.", Palette.Corporate, () => StartMode<RoomfitMode>());
            ModeCard(s, 1, "MODE 02", "ROOM JAM", "REAL-SPACE PACKING", "Your actual room is the board. How much furniture can it take?", Palette.Accent, () => StartMode<JamMode>());
            ModeCard(s, 2, "MODE 03", "ANOMALY", "SPATIAL OBSERVATION", "Memorise the room. Turn around. Something has changed.", Palette.Ink, () => StartMode<AnomalyMode>());

            var sound = UIKit.Button(s, Sfx.Muted ? "SOUND: OFF" : "SOUND: ON", null, ButtonStyle.Secondary, 28);
            sound.onClick.AddListener(() => { Sfx.SetMuted(!Sfx.Muted); UIKit.SetButtonText(sound, Sfx.Muted ? "SOUND: OFF" : "SOUND: ON"); });
            UIKit.Place((RectTransform)sound.transform, new Vector2(0, 0), new Vector2(40, 130), new Vector2(310, 96), Vector2.zero);

            var occl = UIKit.Button(s, OcclusionLabel(), null, ButtonStyle.Secondary, 28);
            occl.onClick.AddListener(() => { SetOcclusionAllowed(!OcclusionAllowed); UIKit.SetButtonText(occl, OcclusionLabel()); });
            UIKit.Place((RectTransform)occl.transform, new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(330, 96), new Vector2(0.5f, 0));

            var about = UIKit.Button(s, "ABOUT", ShowAbout, ButtonStyle.Secondary, 28);
            UIKit.Place((RectTransform)about.transform, new Vector2(1, 0), new Vector2(-40, 130), new Vector2(310, 96), new Vector2(1, 0));

            var foot = UIKit.Label(s, "LICENSED TO: THIS ROOM   //   ALL MODES AVAILABLE   //   ARCORE", 22, Palette.InkSoft, TextAnchor.MiddleCenter);
            UIKit.Strip(foot.rectTransform, false, 50, 50, 40);
        }

        string OcclusionLabel() => AR.OcclusionSupported || Application.isEditor
            ? (OcclusionAllowed ? "DEPTH OCCLUSION: ON" : "DEPTH OCCLUSION: OFF")
            : "DEPTH: UNSUPPORTED";

        void ModeCard(RectTransform s, int index, string code, string title, string subtitle, string body, Color accent, Action onClick)
        {
            var card = UIKit.Button(s, "", onClick, ButtonStyle.Secondary, 10);
            var rt = (RectTransform)card.transform;
            UIKit.Place(rt, new Vector2(0.5f, 1), new Vector2(0, -490 - index * 290), new Vector2(980, 260), new Vector2(0.5f, 1));
            var bar = UIKit.Panel(rt, accent, "Bar"); bar.raycastTarget = false;
            bar.rectTransform.anchorMin = new Vector2(0, 0); bar.rectTransform.anchorMax = new Vector2(0, 1);
            bar.rectTransform.pivot = new Vector2(0, 0.5f); bar.rectTransform.sizeDelta = new Vector2(22, 0); bar.rectTransform.anchoredPosition = Vector2.zero;
            var c = UIKit.Label(rt, code, 24, Palette.InkSoft, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(c.rectTransform, new Vector2(0, 1), new Vector2(60, -22), new Vector2(400, 40), new Vector2(0, 1));
            var t = UIKit.Label(rt, title, 64, Palette.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0, 1), new Vector2(58, -58), new Vector2(560, 80), new Vector2(0, 1));
            var st = UIKit.Label(rt, subtitle, 28, accent == Palette.Ink ? Palette.InkSoft : accent, TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.Place(st.rectTransform, new Vector2(1, 1), new Vector2(-40, -30), new Vector2(440, 40), new Vector2(1, 1));
            var b = UIKit.Label(rt, body, 30, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(b.rectTransform, new Vector2(0, 1), new Vector2(60, -150), new Vector2(880, 90), new Vector2(0, 1));
            var icon = UIKit.Panel(rt, Color.white, "Icon"); icon.raycastTarget = false;
            icon.sprite = index == 0 ? Sprites.GridIcon : index == 1 ? Sprites.RoomIcon : Sprites.EyeIcon;
            icon.color = accent;
            UIKit.Place(icon.rectTransform, new Vector2(1, 1), new Vector2(-40, -80), new Vector2(64, 64), new Vector2(1, 1));
        }

        void ShowAbout()
        {
            var panel = UIKit.Panel(Safe, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.98f), "About");
            UIKit.Stretch(panel.rectTransform);
            var logo = Logo(panel.rectTransform, 80);
            UIKit.Place(logo.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(1000, 110), new Vector2(0.5f, 1));
            var body = UIKit.Label(panel.rectTransform,
                "A markerless AR game about ordinary furniture behaving incorrectly.\n\n" +
                "<b>ROOMFIT</b>  Spatial puzzles on a scalable showroom canvas. Furniture scales with the canvas.\n" +
                "<b>ROOM JAM</b>  Pack your real room. Plane detection decides what fits.\n" +
                "<b>ANOMALY</b>  Memorise, look away, find what changed.\n\n" +
                "AR: horizontal + vertical plane detection, raycasts, plane-attached anchors, ARCore light estimation, " +
                "optional environment-depth occlusion, real-time shadows on detected surfaces, tracking-loss recovery.\n\n" +
                "All models, textures and sounds are generated procedurally by the game.\n\n" +
                "Course project: ‘AR Interactive Room Designer’ (Unity, C#, AR Foundation) — evolved.\n\n" +
                "ROOM//ERROR prioritises believable spatial gameplay over realistic furniture simulation.",
                32, Palette.Ink, TextAnchor.UpperLeft);
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -280), new Vector2(940, 1250), new Vector2(0.5f, 1));
            var close = UIKit.Button(panel.rectTransform, "CLOSE", () => Destroy(panel.gameObject), ButtonStyle.Primary, 36);
            UIKit.Place((RectTransform)close.transform, new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(500, 120), new Vector2(0.5f, 0));
        }

        public void StartMode<T>() where T : Mode
        {
            Debug.Log("[ROOM//ERROR] mode " + typeof(T).Name);
            if (mode != null) Destroy(mode.gameObject);
            var go = new GameObject(typeof(T).Name);
            mode = go.AddComponent<T>();
            mode.Begin(NewScreen(typeof(T).Name));
            mode.ApplyOcclusion();
        }
    }
}
