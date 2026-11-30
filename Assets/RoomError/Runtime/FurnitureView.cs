using System;
using System.Collections;
using System.Collections.Generic;
using RoomError.Logic;
using UnityEngine;

namespace RoomError
{
    public struct PartPose
    {
        public Vector3 Pos;
        public Quaternion Rot;
        public Vector3 Scale;

        public static PartPose Of(Transform t) => new PartPose { Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale };
    }

    /// <summary>A part of a model with one local pose per furniture state. Transformations interpolate between poses.</summary>
    public sealed class PartAnim
    {
        public Transform T;
        public PartPose[] Poses;
        public float Delay;
        public float Duration = 0.6f;
        public float Hop;          // arc height (units) when moving between poses
        public bool Wiggle;        // little legs scurry during the move
        public bool Overshoot;     // springy settle
        Renderer[] renderers;

        public PartAnim To(int state, Vector3 pos, Vector3? euler = null, Vector3? scale = null)
        {
            Poses[state] = new PartPose
            {
                Pos = pos,
                Rot = euler.HasValue ? Quaternion.Euler(euler.Value) : Poses[0].Rot,
                Scale = scale ?? Poses[0].Scale,
            };
            return this;
        }

        public PartAnim Hidden(int state, Vector3? pos = null)
        {
            Poses[state] = new PartPose { Pos = pos ?? Poses[0].Pos, Rot = Poses[0].Rot, Scale = Vector3.zero };
            return this;
        }

        public PartAnim Timing(float delay, float duration) { Delay = delay; Duration = duration; return this; }

        public void Apply(int from, int to, float t)
        {
            var a = Poses[from];
            var b = Poses[to];
            float local = Duration <= 0 ? 1 : Mathf.Clamp01((t - Delay) / Duration);
            float e = Overshoot ? EaseOutBack(local) : EaseInOut(local);
            var pos = Vector3.LerpUnclamped(a.Pos, b.Pos, e);
            if (Hop > 0) pos.y += Mathf.Sin(local * Mathf.PI) * Hop;
            var rot = Quaternion.SlerpUnclamped(a.Rot, b.Rot, e);
            if (Wiggle && local > 0 && local < 1) rot *= Quaternion.Euler(Mathf.Sin(Time.time * 40f + Delay * 17f) * 28f * Mathf.Sin(local * Mathf.PI), 0, 0);
            var scale = Vector3.LerpUnclamped(a.Scale, b.Scale, Mathf.Clamp01(e));
            T.localPosition = pos;
            T.localRotation = rot;
            T.localScale = scale;
            SetVisible(scale.sqrMagnitude > 1e-6f);
        }

        void SetVisible(bool v)
        {
            renderers ??= T.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers) if (r.enabled != v) r.enabled = v;
        }

        static float EaseInOut(float x) => x < 0.5f ? 4 * x * x * x : 1 - Mathf.Pow(-2 * x + 2, 3) / 2;
        static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2); }
    }

    /// <summary>
    /// A piece of furniture in the world. The root is in logical units (1 unit = 1 ROOMFIT cell); the root's uniform
    /// scale converts units to metres. Its origin is the pivot cell's centre, on the floor (or wall base).
    /// </summary>
    public sealed class FurnitureView : MonoBehaviour
    {
        public FurnitureDef Def { get; private set; }
        public int State { get; private set; }
        public bool Animating { get; private set; }
        public Transform Model { get; private set; }
        public SfxId TransformSound = SfxId.Fold;
        public int Id;

        readonly List<PartAnim> parts = new List<PartAnim>();
        readonly List<BoxCollider> colliders = new List<BoxCollider>();
        Renderer[] renderers;
        Material[][] originals;
        bool ghosted;
        Coroutine anim;

        public event Action<FurnitureView> StateChanged;

        public void Init(FurnitureDef def, Transform model)
        {
            Def = def;
            Model = model;
            var p = def.Pivot;
            model.localPosition = new Vector3(-(p.X + 0.5f), 0, -(p.Y + 0.5f));
            RebuildColliders();
        }

        public PartAnim Part(Transform t)
        {
            var pa = new PartAnim { T = t, Poses = new PartPose[Def.States.Length] };
            var now = PartPose.Of(t);
            for (int i = 0; i < pa.Poses.Length; i++) pa.Poses[i] = now;
            parts.Add(pa);
            return pa;
        }

        /// <summary>Apply the current state's poses immediately (used once after building a model).</summary>
        public void SnapToState()
        {
            foreach (var p in parts) p.Apply(State, State, 1f);
            RebuildColliders();
        }

        public float AnimationLength
        {
            get { float m = 0; foreach (var p in parts) m = Mathf.Max(m, p.Delay + p.Duration); return Mathf.Max(0.05f, m); }
        }

        public void SetState(int state, bool animate)
        {
            state = Mathf.Clamp(state, 0, Def.States.Length - 1);
            if (state == State && !Animating) return;
            int from = State;
            State = state;
            if (anim != null) StopCoroutine(anim);
            if (animate && isActiveAndEnabled)
            {
                anim = StartCoroutine(Animate(from, state));
                Sfx.PlayAt(TransformSound, transform.position, 0.9f);
            }
            else
            {
                foreach (var p in parts) p.Apply(state, state, 1f);
                Animating = false;
            }
            RebuildColliders();
            StateChanged?.Invoke(this);
        }

        IEnumerator Animate(int from, int to)
        {
            Animating = true;
            float len = AnimationLength, t = 0;
            while (t < len)
            {
                t += Time.deltaTime;
                foreach (var p in parts) p.Apply(from, to, t);
                yield return null;
            }
            foreach (var p in parts) p.Apply(from, to, len + 1);
            Animating = false;
            anim = null;
        }

        /// <summary>Simplified collision geometry: one box per footprint rectangle of the current state.</summary>
        void RebuildColliders()
        {
            var st = Def.States[State];
            var rects = st.Rects();
            while (colliders.Count < rects.Count) colliders.Add(gameObject.AddComponent<BoxCollider>());
            var pv = Def.Pivot;
            for (int i = 0; i < colliders.Count; i++)
            {
                var c = colliders[i];
                c.enabled = i < rects.Count;
                if (!c.enabled) continue;
                var (x, y, w, d) = rects[i];
                c.center = new Vector3(x + w * 0.5f - pv.X - 0.5f, st.Height * 0.5f, y + d * 0.5f - pv.Y - 0.5f);
                c.size = new Vector3(w, st.Height, d);
            }
        }

        public void SetCollidersEnabled(bool on)
        {
            var rects = Def.States[State].Rects().Count;
            for (int i = 0; i < colliders.Count; i++) colliders[i].enabled = on && i < rects;
        }

        public Bounds WorldBounds()
        {
            var b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (var c in colliders)
            {
                if (!c.enabled) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            return b;
        }

        /// <summary>Oriented boxes (metres) of the current or a hypothetical state, for ROOM JAM collision.</summary>
        public List<Box> Boxes(int state, Vector3 position, float yawDeg, float scale) => BoxesFor(Def, state, position, yawDeg, scale);

        public static List<Box> BoxesFor(FurnitureDef def, int state, Vector3 position, float yawDeg, float scale)
        {
            var st = def.States[state];
            var pv = def.Pivot;
            var rot = Quaternion.Euler(0, yawDeg, 0);
            var list = new List<Box>();
            foreach (var (x, y, w, d) in st.Rects())
            {
                var local = new Vector3(x + w * 0.5f - pv.X - 0.5f, 0, y + d * 0.5f - pv.Y - 0.5f) * scale;
                var c = position + rot * local;
                list.Add(new Box
                {
                    CX = c.x, CZ = c.z, HalfW = w * 0.5f * scale - 0.005f, HalfD = d * 0.5f * scale - 0.005f,
                    Yaw = yawDeg * Mathf.Deg2Rad, YMin = position.y, YMax = position.y + st.Height * scale,
                });
            }
            return list;
        }

        Material currentGhost;

        public void SetGhost(Material ghost)
        {
            if (ghosted && ghost == currentGhost) return;
            currentGhost = ghost;
            CacheRenderers();
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = ghost;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghosted = true;
        }

        public void ClearGhost()
        {
            if (!ghosted) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterials = originals[i];
                renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            ghosted = false;
            currentGhost = null;
        }

        public void SetVisible(bool v)
        {
            CacheRenderers();
            foreach (var r in renderers) r.forceRenderingOff = !v;
        }

        void CacheRenderers()
        {
            if (renderers != null) return;
            renderers = GetComponentsInChildren<Renderer>(true);
            originals = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) originals[i] = renderers[i].sharedMaterials;
        }
    }
}
