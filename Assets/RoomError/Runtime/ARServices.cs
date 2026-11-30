using System.Collections.Generic;
using RoomError.Logic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace RoomError
{
    /// <summary>
    /// Thin layer over AR Foundation: raycasts, plane-polygon support tests, wall intersection, anchors,
    /// tracking state and optional features (occlusion). Everything that touches the real room goes through here.
    /// </summary>
    public sealed class ARServices : MonoBehaviour
    {
        public ARSession Session;
        public XROrigin Origin;
        public ARPlaneManager Planes;
        public ARRaycastManager Raycasts;
        public ARAnchorManager Anchors;
        public ARCameraManager CameraManager;
        public AROcclusionManager Occlusion;
        public Camera Cam;

        static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        readonly float[] cornerX = new float[4], cornerZ = new float[4];
        public bool EverTracked { get; private set; }
        public float FloorY { get; private set; } = float.NaN;
        public float HorizontalArea { get; private set; }
        public float VerticalArea { get; private set; }
        public int PlaneCount { get; private set; }

        public static bool IsTracking => ARSession.state == ARSessionState.SessionTracking;

        /// <summary>
        /// True while ARCore is (or just was) re-establishing its map: tracking lost, relocalising, or the camera
        /// pose jumped further in one frame than a hand can move it. Modes pause timing and placement meanwhile.
        /// </summary>
        public bool Recalibrating => Time.time < recalibratingUntil;
        public bool AnchorsLost => AnchorFollower.LostCount > 0;
        public int RecalibrationCount { get; private set; }
        float recalibratingUntil;
        Vector3 lastCamPos;
        bool hadCamPos;

        void DetectRecalibration()
        {
            if (Application.isEditor) return; // no real tracking in the editor (tests move the camera freely)
            var p = Cam.transform.position;
            bool jump = hadCamPos && (p - lastCamPos).magnitude > Mathf.Max(0.25f, 3f * Time.unscaledDeltaTime);
            lastCamPos = p; hadCamPos = true;
            bool lost = EverTracked && !IsTracking;
            if (jump || lost)
            {
                if (!Recalibrating) { RecalibrationCount++; Debug.Log($"[ROOM//ERROR] recalibrating (jump={jump}, lost={lost}, reason={ARSession.notTrackingReason})"); }
                recalibratingUntil = Time.time + 1.5f;
            }
        }

        bool meshesVisible = true, linesVisible = true;

        void OnEnable() { if (Planes != null) Planes.trackablesChanged.AddListener(OnPlanesChanged); }
        void OnDisable() { if (Planes != null) Planes.trackablesChanged.RemoveListener(OnPlanesChanged); }

        /// <summary>New planes adopt the current visibility (otherwise freshly detected planes pop their outlines back on).</summary>
        void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            foreach (var p in args.added)
            {
                var r = p.GetComponent<MeshRenderer>(); if (r) r.enabled = meshesVisible;
                var l = p.GetComponent<LineRenderer>(); if (l) l.enabled = meshesVisible && linesVisible;
            }
        }

        void Update()
        {
            if (IsTracking) EverTracked = true;
            DetectRecalibration();
            // Floor estimate: the lowest sizeable upward-facing plane. Tables are higher and smaller.
            float area = 0, vArea = 0, floor = float.PositiveInfinity;
            int n = 0;
            foreach (var p in Planes.trackables)
            {
                bool live = Live(p);
                var mr = p.GetComponent<MeshRenderer>();
                if (mr) { bool show = meshesVisible && live; if (mr.enabled != show) mr.enabled = show; }
                var lr = p.GetComponent<LineRenderer>();
                if (lr) { bool show = meshesVisible && linesVisible && live; if (lr.enabled != show) lr.enabled = show; }
                if (!live) continue;
                n++;
                float a = p.size.x * p.size.y;
                if (p.alignment == PlaneAlignment.HorizontalUp)
                {
                    area += a;
                    if (a > 0.15f && p.transform.position.y < floor) floor = p.transform.position.y;
                }
                else if (p.alignment == PlaneAlignment.Vertical) vArea += a;
            }
            PlaneCount = n;
            HorizontalArea = area;
            VerticalArea = vArea;
            if (!float.IsPositiveInfinity(floor)) FloorY = floor;
        }

        /// <summary>A plane we can rely on: tracked right now and not merged into another.</summary>
        static bool Live(ARPlane p) => p.subsumedBy == null && p.trackingState == TrackingState.Tracking;

        public static string TrackingMessage()
        {
            switch (ARSession.notTrackingReason)
            {
                case NotTrackingReason.Initializing: return "INITIALISING SPATIAL SYSTEM. MOVE YOUR PHONE SLOWLY.";
                case NotTrackingReason.Relocalizing: return "RELOCATING THE ROOM. POINT AT WHERE YOU WERE.";
                case NotTrackingReason.ExcessiveMotion: return "TOO FAST. THE ROOM CANNOT KEEP UP.";
                case NotTrackingReason.InsufficientLight: return "INSUFFICIENT LIGHT. THE SHOWROOM PREFERS BRIGHTNESS.";
                case NotTrackingReason.InsufficientFeatures: return "SURFACE TOO PLAIN. AIM AT TEXTURED AREAS.";
                case NotTrackingReason.CameraUnavailable: return "CAMERA UNAVAILABLE. CHECK CAMERA PERMISSION.";
                default: return "SPATIAL SIGNAL LOST. MOVE SLOWLY.";
            }
        }

        public Vector2 ScreenCentre => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        /// <summary>Raycast against detected plane polygons. <paramref name="mask"/> filters by alignment.</summary>
        public bool RaycastPlane(Vector2 screen, out Pose pose, out ARPlane plane, bool allowHorizontal = true, bool allowVertical = false)
        {
            pose = default; plane = null;
            if (!Raycasts.Raycast(screen, hits, TrackableType.PlaneWithinPolygon)) return false;
            foreach (var h in hits)
            {
                var p = Planes.GetPlane(h.trackableId);
                if (p == null || !Live(p)) continue;
                bool horiz = p.alignment == PlaneAlignment.HorizontalUp;
                bool vert = p.alignment == PlaneAlignment.Vertical;
                if ((horiz && allowHorizontal) || (vert && allowVertical))
                {
                    pose = h.pose; plane = p;
                    return true;
                }
            }
            return false;
        }

        static bool InsidePolygon(ARPlane plane, Vector3 world, float margin = 0)
        {
            var local = plane.transform.InverseTransformPoint(world);
            var poly = plane.boundary;
            if (poly.Length < 3) return false;
            bool inside = false;
            float x = local.x, y = local.z;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                var a = poly[i]; var b = poly[j];
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y + 1e-9f) + a.x) inside = !inside;
            }
            if (inside || margin <= 0) return inside;
            // Near-boundary tolerance: accept points within 'margin' of an edge.
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if (DistToSegment(new Vector2(x, y), poly[i], poly[j]) < margin) return true;
            return false;
        }

        /// <summary>
        /// Is the point within the wall's horizontal extent? ARCore wall polygons rarely reach the floor,
        /// so walls are treated as floor-to-ceiling over the span they were detected.
        /// </summary>
        static bool WithinWallSpan(ARPlane p, Vector3 world, float margin)
        {
            var local = p.transform.InverseTransformPoint(world);
            bool xHorizontal = Mathf.Abs(Vector3.Dot(p.transform.right, Vector3.up)) < Mathf.Abs(Vector3.Dot(p.transform.forward, Vector3.up));
            float v = xHorizontal ? local.x : local.z;
            float min = float.MaxValue, max = float.MinValue;
            var poly = p.boundary;
            for (int i = 0; i < poly.Length; i++)
            {
                float c = xHorizontal ? poly[i].x : poly[i].y;
                if (c < min) min = c;
                if (c > max) max = c;
            }
            return poly.Length >= 3 && v >= min - margin && v <= max + margin;
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Fraction of sample points lying on some detected upward plane at about height y.</summary>
        public float FloorSupport(List<Vector3> points, float y, float heightTolerance = 0.06f)
        {
            if (points.Count == 0) return 0;
            int ok = 0;
            foreach (var pt in points)
            {
                var q = new Vector3(pt.x, y, pt.z);
                foreach (var p in Planes.trackables)
                {
                    if (!Live(p) || p.alignment != PlaneAlignment.HorizontalUp) continue;
                    if (Mathf.Abs(p.transform.position.y - y) > heightTolerance) continue;
                    if (InsidePolygon(p, q, 0.04f)) { ok++; break; }
                }
            }
            return ok / (float)points.Count;
        }

        /// <summary>Fraction of sample points lying on the given wall plane's polygon.</summary>
        public float WallSupport(ARPlane wall, List<Vector3> points)
        {
            if (wall == null || points.Count == 0) return 0;
            int ok = 0;
            foreach (var pt in points) if (WithinWallSpan(wall, pt, 0.04f)) ok++;
            return ok / (float)points.Count;
        }

        /// <summary>True if any box pokes more than <paramref name="tolerance"/> behind a detected wall.</summary>
        public bool IntersectsWall(List<Box> boxes, float tolerance, ARPlane ignore, out ARPlane wall)
        {
            wall = null;
            var xs = cornerX; var zs = cornerZ;
            foreach (var p in Planes.trackables)
            {
                if (p == ignore || !Live(p) || p.alignment != PlaneAlignment.Vertical) continue;
                var n = p.normal; var o = p.transform.position;
                foreach (var b in boxes)
                {
                    b.Corners(xs, zs);
                    for (int i = 0; i < 4; i++)
                        for (int k = 0; k < 2; k++)
                        {
                            var c = new Vector3(xs[i], k == 0 ? b.YMin + 0.05f : b.YMax - 0.02f, zs[i]);
                            float d = Vector3.Dot(c - o, n);
                            if (d < -tolerance && d > -0.6f && WithinWallSpan(p, c - n * d, 0.1f)) { wall = p; return true; }
                        }
                }
            }
            return false;
        }

        /// <summary>Nearest wall within <paramref name="maxDist"/> of a point (horizontal distance), for snapping.</summary>
        public ARPlane NearestWall(Vector3 point, float maxDist, out float distance)
        {
            ARPlane best = null; distance = maxDist;
            foreach (var p in Planes.trackables)
            {
                if (!Live(p) || p.alignment != PlaneAlignment.Vertical) continue;
                float d = Vector3.Dot(point - p.transform.position, p.normal);
                if (d < -0.05f || d > distance) continue;
                if (!WithinWallSpan(p, point - p.normal * d, 0.2f)) continue;
                best = p; distance = d;
            }
            return best;
        }

        public IEnumerable<ARPlane> HorizontalPlanes()
        {
            foreach (var p in Planes.trackables)
                if (Live(p) && p.alignment == PlaneAlignment.HorizontalUp) yield return p;
        }

        public IEnumerable<ARPlane> VerticalPlanes()
        {
            foreach (var p in Planes.trackables)
                if (Live(p) && p.alignment == PlaneAlignment.Vertical) yield return p;
        }

        /// <summary>Random point on a detected floor polygon, or false.</summary>
        public bool RandomFloorPoint(System.Random rng, out Vector3 point, out ARPlane plane)
        {
            point = default; plane = null;
            var floors = new List<ARPlane>();
            float total = 0;
            foreach (var p in HorizontalPlanes())
                if (!float.IsNaN(FloorY) && Mathf.Abs(p.transform.position.y - FloorY) < 0.12f) { floors.Add(p); total += p.size.x * p.size.y; }
            if (floors.Count == 0) return false;
            double r = rng.NextDouble() * total;
            foreach (var p in floors)
            {
                r -= p.size.x * p.size.y;
                if (r > 0) continue;
                for (int tries = 0; tries < 12; tries++)
                {
                    var c = p.centerInPlaneSpace; var e = p.extents;
                    var local = new Vector3(c.x + (float)(rng.NextDouble() * 2 - 1) * e.x, 0, c.y + (float)(rng.NextDouble() * 2 - 1) * e.y);
                    var w = p.transform.TransformPoint(local);
                    if (InsidePolygon(p, w)) { point = w; plane = p; return true; }
                }
                return false;
            }
            return false;
        }

        /// <summary>
        /// Anchor content to the real world with a free world-space anchor (not attached to a plane, so ARCore's
        /// constant plane re-estimation does not drag furniture around). Returns a holder immediately; the holder
        /// follows the ARCore anchor once it exists, smoothing small corrections and snapping on large ones.
        /// Destroying the holder releases the anchor.
        /// </summary>
        public Transform CreateAnchor(Pose pose)
        {
            var holder = new GameObject("AnchorHolder").transform;
            holder.SetPositionAndRotation(pose.position, pose.rotation);
            var follower = holder.gameObject.AddComponent<AnchorFollower>();
            if (Anchors != null && Anchors.enabled && Anchors.subsystem != null) RequestAnchor(follower, pose);
            return holder;
        }

        async void RequestAnchor(AnchorFollower follower, Pose pose)
        {
            try
            {
                var result = await Anchors.TryAddAnchorAsync(pose);
                if (!result.status.IsSuccess() || result.value == null) return;
                if (follower == null) { Destroy(result.value.gameObject); return; }
                follower.Bind(result.value);
            }
            catch (System.Exception e) { Debug.LogWarning("[ROOM//ERROR] anchor request failed: " + e.Message); }
        }

        public static void SetGridAlpha(float a) => Shader.SetGlobalFloat("_RE_GridAlpha", a);

        /// <summary>Show the detection grid only around a point (radius in metres); radius 0 shows it everywhere.</summary>
        public static void SetGridFocus(Vector3 point, float radius) => Shader.SetGlobalVector("_RE_Focus", new Vector4(point.x, point.y, point.z, radius));

        public void SetPlaneVisuals(bool visible)
        {
            meshesVisible = visible; linesVisible = visible;
            foreach (var p in Planes.trackables)
            {
                var r = p.GetComponent<MeshRenderer>(); if (r) r.enabled = visible;
                var l = p.GetComponent<LineRenderer>(); if (l) l.enabled = visible;
            }
        }

        public void SetBoundaryLines(bool visible)
        {
            linesVisible = visible;
            foreach (var p in Planes.trackables) { var l = p.GetComponent<LineRenderer>(); if (l) l.enabled = visible; }
        }

        /// <summary>
        /// Environment-depth occlusion on/off. The manager stays enabled; we only change the requested depth mode
        /// (toggling the component itself throws when the platform has no occlusion subsystem).
        /// </summary>
        public void SetOcclusion(bool on)
        {
            if (Occlusion == null) return;
            Occlusion.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.PreferEnvironmentOcclusion;
            Occlusion.environmentDepthTemporalSmoothingRequested = true;
            Occlusion.requestedEnvironmentDepthMode = on ? EnvironmentDepthMode.Medium : EnvironmentDepthMode.Disabled;
        }

        public bool OcclusionSupported
        {
            get
            {
                if (Occlusion == null || Occlusion.descriptor == null) return false;
                return Occlusion.descriptor.environmentDepthImageSupported == Supported.Supported;
            }
        }

        readonly Plane[] frustum = new Plane[6];
        int frustumFrame = -1;

        public bool IsVisible(Bounds b, float margin = 1.05f)
        {
            if (frustumFrame != Time.frameCount) { GeometryUtility.CalculateFrustumPlanes(Cam, frustum); frustumFrame = Time.frameCount; }
            b.Expand(b.size * (margin - 1));
            if (!GeometryUtility.TestPlanesAABB(frustum, b)) return false;
            return Vector3.Distance(Cam.transform.position, b.center) < 15f;
        }

        public Vector3 CameraPos => Cam.transform.position;
        public Vector3 CameraFlatForward
        {
            get { var f = Cam.transform.forward; f.y = 0; return f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized; }
        }
    }
}
