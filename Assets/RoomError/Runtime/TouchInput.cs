using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TPhase = UnityEngine.InputSystem.TouchPhase;

namespace RoomError
{
    /// <summary>
    /// Minimal gesture layer: taps on the world (not on UI), one-finger drag, two-finger pinch and twist.
    /// Touch complements walking: it never moves the camera.
    /// </summary>
    public static class TouchInput
    {
        public static bool Tapped { get; private set; }
        public static Vector2 TapPosition { get; private set; }
        public static bool Dragging { get; private set; }
        public static Vector2 DragPosition { get; private set; }
        public static float PinchRatio { get; private set; } = 1;
        public static float TwistDegrees { get; private set; }
        public static int WorldTouchCount { get; private set; }

        struct Track { public Vector2 start; public float time; public bool overUI; public bool moved; }
        static readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();
        static readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        static PointerEventData ped;
        static float lastDist, lastAngle;
        static bool twoActive, enabled;
        static Vector2 mouseDown; static float mouseTime; static bool mouseOverUI;

        public static void Enable()
        {
            if (enabled) return;
            EnhancedTouchSupport.Enable();
            enabled = true;
        }

        public static bool OverUI(Vector2 pos)
        {
            if (EventSystem.current == null) return false;
            if (ped == null || ped.currentInputModule == null) ped = new PointerEventData(EventSystem.current);
            ped.position = pos;
            uiHits.Clear();
            EventSystem.current.RaycastAll(ped, uiHits);
            return uiHits.Count > 0;
        }

        public static void Tick()
        {
            Tapped = false; Dragging = false; PinchRatio = 1; TwistDegrees = 0;
            var touches = ETouch.activeTouches;
            int world = 0;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                int id = t.touchId;
                if (t.phase == TPhase.Began)
                    tracks[id] = new Track { start = t.screenPosition, time = Time.unscaledTime, overUI = OverUI(t.screenPosition) };
                if (!tracks.TryGetValue(id, out var tr)) continue;
                if (!tr.overUI) world++;
                if (!tr.moved && (t.screenPosition - tr.start).magnitude > Mathf.Max(18f, Screen.dpi * 0.12f)) { tr.moved = true; tracks[id] = tr; }
                if (t.phase == TPhase.Ended)
                {
                    if (!tr.overUI && !tr.moved && Time.unscaledTime - tr.time < 0.4f && touches.Count == 1)
                    {
                        Tapped = true; TapPosition = t.screenPosition;
                    }
                    tracks.Remove(id);
                }
                else if (t.phase == TPhase.Canceled) tracks.Remove(id);
                else if (touches.Count == 1 && !tr.overUI && tr.moved) { Dragging = true; DragPosition = t.screenPosition; }
            }
            WorldTouchCount = world;

            if (touches.Count == 2 && world == 2)
            {
                var a = touches[0].screenPosition; var b = touches[1].screenPosition;
                float dist = Vector2.Distance(a, b);
                float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                if (twoActive && lastDist > 1)
                {
                    PinchRatio = dist / lastDist;
                    TwistDegrees = Mathf.DeltaAngle(lastAngle, ang);
                }
                lastDist = dist; lastAngle = ang; twoActive = true;
            }
            else twoActive = false;

#if UNITY_EDITOR || UNITY_STANDALONE
            var mouse = Mouse.current;
            if (mouse != null && touches.Count == 0)
            {
                var pos = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame) { mouseDown = pos; mouseTime = Time.unscaledTime; mouseOverUI = OverUI(pos); }
                if (mouse.leftButton.wasReleasedThisFrame && !mouseOverUI && (pos - mouseDown).magnitude < 10 && Time.unscaledTime - mouseTime < 0.4f)
                { Tapped = true; TapPosition = pos; }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) PinchRatio = 1 + Mathf.Sign(scroll) * 0.05f;
            }
#endif
        }
    }
}
