using System.Collections.Generic;
using RoomError.Logic;
using UnityEngine;

namespace RoomError
{
    /// <summary>
    /// The ROOMFIT canvas, built entirely in logical units (1 unit = 1 cell) and centred on its parent.
    /// The parent's single uniform scale turns units into metres, so the board, fixtures, furniture,
    /// colliders, highlights and effects all scale together.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        public LevelDef Level { get; private set; }
        CanvasScale units;
        readonly List<MeshRenderer> highlights = new List<MeshRenderer>();
        Material hiValid, hiInvalid, hiNeutral;
        WorldText plaque;
        Transform cursor;

        public static BoardView Build(LevelDef level, Transform parent)
        {
            var go = new GameObject("Board " + level.Id);
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<BoardView>();
            b.Level = level;
            b.units = new CanvasScale(level.Width, level.Depth, 1);
            b.Construct();
            return b;
        }

        static Transform Mesh(Transform parent, string name, Mesh mesh, Material m, Vector3 pos, Vector3 scale, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void Construct()
        {
            int w = Level.Width, d = Level.Depth;
            var t = transform;

            // Product demonstration platform.
            Mesh(t, "Platform", MeshKit.ChamferBox(new Vector3(w + 1.0f, 0.45f, d + 1.0f), 0.12f), Palette.Lit(Palette.Hex("E7E1D6"), 0.25f), new Vector3(0, -0.23f, 0), Vector3.one);
            Mesh(t, "PlatformTrim", MeshKit.ChamferBox(new Vector3(w + 1.06f, 0.08f, d + 1.06f), 0.03f), Palette.Lit(Palette.Corporate, 0.4f), new Vector3(0, -0.42f, 0), Vector3.one);

            // Carpet-tile drafting surface with the cell grid baked in.
            var surfMat = Palette.LitTextured(Sprites.BoardTexture(w, d), 0.08f);
            var surf = Mesh(t, "Surface", MeshKit.Quad, surfMat, new Vector3(0, 0.002f, 0), new Vector3(w, 1, d), false);
            surf.GetComponent<MeshRenderer>().receiveShadows = true;

            // Masking-tape boundary, laid by hand (slightly crooked, overlapping at the corners).
            var rng = new System.Random(w * 13 + d);
            var tape = Palette.Lit(Palette.Tape, 0.15f);
            float tw = 0.2f;
            void Tape(Vector3 c, float len, bool alongX)
            {
                var tr = Mesh(t, "Tape", MeshKit.ChamferBox(alongX ? new Vector3(len, 0.025f, tw) : new Vector3(tw, 0.025f, len), 0.005f), tape, c, Vector3.one, false);
                tr.localEulerAngles = new Vector3(0, (float)(rng.NextDouble() - 0.5) * 1.2f, 0);
            }
            Tape(new Vector3(0, 0.014f, -d / 2f - tw / 2), w + 0.5f, true);
            Tape(new Vector3(0, 0.014f, d / 2f + tw / 2), w + 0.35f, true);
            Tape(new Vector3(-w / 2f - tw / 2, 0.016f, 0), d + 0.45f, false);
            Tape(new Vector3(w / 2f + tw / 2, 0.016f, 0), d + 0.4f, false);

            // Structural fixtures: concrete columns with a hazard band.
            var concrete = Palette.Lit(Palette.Concrete, 0.15f);
            var hazard = Palette.LitTextured(Sprites.Stripes(Palette.Warning, Palette.Ink), 0.2f);
            int col = 1;
            foreach (var c in Level.Blocked())
            {
                units.CellCentre(c, out var x, out var z);
                Mesh(t, "Column", MeshKit.ChamferBox(new Vector3(0.9f, 3.4f, 0.9f), 0.05f), concrete, new Vector3(x, 1.7f, z), Vector3.one);
                Mesh(t, "Hazard", MeshKit.ChamferBox(new Vector3(0.94f, 0.35f, 0.94f), 0.03f), hazard, new Vector3(x, 0.2f, z), Vector3.one);
                var lbl = WorldText.Create(t, $"COL-{col++:00}", 0.22f, Palette.Ink, null, 0.9f);
                lbl.transform.localPosition = new Vector3(x, 2.6f, z - 0.46f);
            }

            // Rulers along the near and left edges: tick per unit, a number every unit.
            var tick = Palette.Lit(Palette.Ink, 0.2f);
            for (int i = 0; i <= w; i++)
            {
                float x = i - w / 2f;
                float len = i % 5 == 0 ? 0.32f : 0.18f;
                Mesh(t, "Tick", MeshKit.ChamferBox(new Vector3(0.025f, 0.01f, len), 0f), tick, new Vector3(x, 0.006f, -d / 2f - 0.3f - len / 2), Vector3.one, false);
                if (i < w)
                {
                    var n = WorldText.Create(t, (i + 1).ToString(), 0.18f, Palette.InkSoft, null, 0.4f);
                    n.transform.localPosition = new Vector3(x + 0.5f, 0.008f, -d / 2f - 0.38f);
                    n.transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
            }
            for (int j = 0; j <= d; j++)
            {
                float z = j - d / 2f;
                float len = j % 5 == 0 ? 0.32f : 0.18f;
                Mesh(t, "Tick", MeshKit.ChamferBox(new Vector3(len, 0.01f, 0.025f), 0f), tick, new Vector3(-w / 2f - 0.3f - len / 2, 0.006f, z), Vector3.one, false);
            }

            // Cursor marker hovering over the target cell (scales with the board, like everything else).
            cursor = Mesh(t, "Cursor", MeshKit.Ring, Palette.Additive(new Color(1, 1, 1, 0.65f)), Vector3.zero, new Vector3(0.48f, 1, 0.48f), false);
            cursor.gameObject.SetActive(false);

            hiValid = Palette.Unlit(new Color(0.24f, 0.86f, 0.52f, 0.45f));
            hiInvalid = Palette.Unlit(new Color(1f, 0.29f, 0.29f, 0.5f));
            hiNeutral = Palette.Unlit(new Color(0.56f, 0.70f, 0.91f, 0.35f));
        }

        /// <summary>Plaque on the front of the platform stating the scale. Updated when the canvas is resized.</summary>
        public void SetPlaque(CanvasScale physical)
        {
            if (plaque == null)
            {
                plaque = WorldText.Create(transform, "", 0.34f, Palette.Ink, Palette.Paper, Level.Width + 0.6f);
                plaque.transform.localPosition = new Vector3(0, -0.22f, -Level.Depth / 2f - 0.52f);
                plaque.transform.localRotation = Quaternion.identity;
            }
            plaque.Text.text = $"{Level.Id}  ·  {Level.Name}  ·  {Level.Width}×{Level.Depth} UNITS  ·  1 UNIT = {physical.MetresPerUnit * 100f:0.0} CM  ·  SCALE 1:{physical.LifeSizeRatio:0.0}";
        }

        public void ShowCells(IEnumerable<Cell> cells, bool? valid)
        {
            int i = 0;
            var mat = valid == true ? hiValid : valid == false ? hiInvalid : hiNeutral;
            foreach (var c in cells)
            {
                if (c.X < 0 || c.Y < 0 || c.X >= Level.Width || c.Y >= Level.Depth) continue;
                if (i >= highlights.Count)
                {
                    var tr = Mesh(transform, "Highlight", MeshKit.Quad, mat, Vector3.zero, new Vector3(0.9f, 1, 0.9f), false);
                    highlights.Add(tr.GetComponent<MeshRenderer>());
                }
                var r = highlights[i++];
                units.CellCentre(c, out var x, out var z);
                r.transform.localPosition = new Vector3(x, 0.03f, z);
                r.sharedMaterial = mat;
                r.enabled = true;
            }
            for (; i < highlights.Count; i++) highlights[i].enabled = false;
        }

        public void HideCells() { foreach (var h in highlights) h.enabled = false; }

        public void ShowCursor(Cell? c)
        {
            cursor.gameObject.SetActive(c.HasValue);
            if (!c.HasValue) return;
            units.CellCentre(c.Value, out var x, out var z);
            cursor.localPosition = new Vector3(x, 0.035f + Mathf.Sin(Time.time * 4) * 0.01f, z);
        }

        public Vector3 CellLocal(Cell c)
        {
            units.CellCentre(c, out var x, out var z);
            return new Vector3(x, 0, z);
        }

        /// <summary>Board cell under a world-space ray (intersecting the canvas surface), or null if it misses the board.</summary>
        public bool CellUnderRay(Ray worldRay, out Cell cell, out bool onBoard)
        {
            cell = default; onBoard = false;
            var plane = new Plane(transform.up, transform.position);
            if (!plane.Raycast(worldRay, out float dist)) return false;
            var local = transform.InverseTransformPoint(worldRay.GetPoint(dist));
            cell = units.CellAt(local.x, local.z);
            onBoard = cell.X >= 0 && cell.Y >= 0 && cell.X < Level.Width && cell.Y < Level.Depth;
            // Allow a little slack outside the canvas so pieces can be aimed at edges.
            return local.x > -Level.Width / 2f - 2 && local.x < Level.Width / 2f + 2 && local.z > -Level.Depth / 2f - 2 && local.z < Level.Depth / 2f + 2;
        }
    }
}
