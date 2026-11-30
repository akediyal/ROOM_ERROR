using System.Collections.Generic;
using NUnit.Framework;
using RoomError.Logic;
using UnityEngine;

namespace RoomError.Tests
{
    /// <summary>
    /// Visual/logic consistency: every furniture model, in every state, must sit inside the footprint and height
    /// its rules claim. If these drift apart, the player sees collisions that do not match what is rendered.
    /// </summary>
    public class ModelTests
    {
        static IEnumerable<FurnitureKind> Kinds() => (FurnitureKind[])System.Enum.GetValues(typeof(FurnitureKind));

        [TestCaseSource(nameof(Kinds))]
        public void ModelMatchesFootprintInEveryState(FurnitureKind kind)
        {
            var root = new GameObject("TestRoot");
            try
            {
                var view = FurnitureBuilder.Build(kind, root.transform, 1);
                var def = view.Def;
                var pv = def.Pivot;
                for (int s = 0; s < def.States.Length; s++)
                {
                    view.SetState(s, false);
                    var st = def.States[s];
                    var b = RenderedBounds(view);
                    float xmin = st.MinX - pv.X - 0.5f, xmax = st.MaxX + 1 - pv.X - 0.5f;
                    float zmin = st.MinY - pv.Y - 0.5f, zmax = st.MaxY + 1 - pv.Y - 0.5f;
                    const float tol = 0.2f; // handles, cushions and leans may overhang a little
                    string where = $"{kind}/{st.Name}: rendered {b.min:F2}..{b.max:F2}, footprint x[{xmin},{xmax}] z[{zmin},{zmax}] h{st.Height}";
                    Assert.GreaterOrEqual(b.min.x, xmin - tol, where);
                    Assert.LessOrEqual(b.max.x, xmax + tol, where);
                    Assert.GreaterOrEqual(b.min.z, zmin - tol, where);
                    Assert.LessOrEqual(b.max.z, zmax + tol, where);
                    Assert.GreaterOrEqual(b.min.y, -0.05f, where);
                    Assert.LessOrEqual(b.max.y, st.Height + 0.35f, where);
                    // The model should also fill most of its footprint: no tiny model on a big footprint.
                    if (def.Mount == Mount.Floor)
                        Assert.Greater((b.size.x * b.size.z) / ((xmax - xmin) * (zmax - zmin)), 0.45f, where + " (fills footprint)");
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        static Bounds RenderedBounds(FurnitureView view)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in view.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.transform.lossyScale.sqrMagnitude < 1e-6f) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                // Transform the mesh's local bounds corners into the view's local space.
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = view.transform.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }
    }
}
