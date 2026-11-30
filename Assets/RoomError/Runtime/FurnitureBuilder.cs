using RoomError.Logic;
using UnityEngine;

namespace RoomError
{
    /// <summary>
    /// Builds the stylised furniture library from chamfered boxes, cylinders and spheres.
    /// Models are authored in logical units: cell (0,0) spans x,z in [0,1]; +Z is the furniture's front; Y is up.
    /// Wall pieces: z = 0 is the wall, y = 0 is the mounting base.
    /// </summary>
    public static class FurnitureBuilder
    {
        sealed class Ctx
        {
            public FurnitureView View;
            public Transform Root;
            public System.Random Rng;
            public Color Fabric;
        }

        static readonly Color[] fabrics = { Palette.FabricTeal, Palette.FabricRust, Palette.FabricMustard, Palette.FabricBlue, Palette.FabricSage };

        public static FurnitureView Build(FurnitureKind kind, Transform parent, int variant = 0)
        {
            var def = FurnitureCatalog.Get(kind);
            var go = new GameObject(def.Code + " " + def.Name);
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<FurnitureView>();
            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            view.Init(def, model);
            var ctx = new Ctx { View = view, Root = model, Rng = new System.Random(variant * 7919 + (int)kind), Fabric = fabrics[Mathf.Abs(variant + (int)kind) % fabrics.Length] };

            switch (kind)
            {
                case FurnitureKind.Chair: Chair(ctx, model, 3.4f); break;
                case FurnitureKind.Sofa: Sofa(ctx, model); break;
                case FurnitureKind.Table: Table(ctx, model, 3, 2); break;
                case FurnitureKind.Bench: Table(ctx, model, 5, 1); break;
                case FurnitureKind.Cabinet: Cabinet(ctx, model); break;
                case FurnitureKind.Lamp: Lamp(ctx, model, new Vector3(0.5f, 0, 0.5f), 1f, 1f); break;
                case FurnitureKind.GiantLamp: Lamp(ctx, model, new Vector3(1f, 0, 1f), 2.2f, 15f / 6.4f); break;
                case FurnitureKind.Plant: Plant(ctx, model); break;
                case FurnitureKind.FusedSofa: FusedSofa(ctx, model); break;
                case FurnitureKind.TallChair: Chair(ctx, model, 11f); break;
                case FurnitureKind.ChairLadder: ChairLadder(ctx, model); break;
                case FurnitureKind.MurphyBed: MurphyBed(ctx, model); break;
                case FurnitureKind.SofaCentipede: Centipede(ctx, model); break;
                case FurnitureKind.InfiniteDrawer: InfiniteDrawer(ctx, model); break;
                case FurnitureKind.RecursiveChair: RecursiveChair(ctx, model); break;
                case FurnitureKind.SuspiciousPlant: SuspiciousPlant(ctx, model); break;
                case FurnitureKind.WallShelf: WallShelf(ctx, model); break;
                case FurnitureKind.Painting: Painting(ctx, model); break;
                case FurnitureKind.WallPlant: WallPlant(ctx, model); break;
                case FurnitureKind.WallClock: WallClock(ctx, model); break;
                case FurnitureKind.WallChair: WallChair(ctx, model); break;
            }
            view.SnapToState();
            return view;
        }

        // ------------------------------------------------------------------ primitives

        static Transform Node(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static Transform Mesh(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            return go.transform;
        }

        static Transform Box(Transform parent, Vector3 center, Vector3 size, Color c, float smooth = 0.3f, string name = "Box", Vector3 euler = default) =>
            Mesh(parent, name, MeshKit.ChamferBox(size), Palette.Lit(c, smooth), center, Vector3.one, euler);

        static Transform Cyl(Transform parent, Vector3 center, float radius, float height, Color c, float smooth = 0.4f, Vector3 euler = default) =>
            Mesh(parent, "Cyl", MeshKit.Cylinder, Palette.Lit(c, smooth), center, new Vector3(radius * 2, height, radius * 2), euler);

        static Transform Cone(Transform parent, Vector3 center, float rBottom, float rTop, float height, Material m) =>
            Mesh(parent, "Cone", MeshKit.Frustum(rBottom, rTop), m, center, new Vector3(1, height, 1));

        static Transform Ball(Transform parent, Vector3 center, Vector3 size, Color c, Vector3 euler = default) =>
            Mesh(parent, "Ball", MeshKit.Sphere, Palette.Lit(c, 0.25f), center, size, euler);

        // ------------------------------------------------------------------ catalogue-normal furniture

        /// <summary>Chair occupying [0,2]x[0,2], front towards +Z. Returns the parts for reuse by the chairladder.</summary>
        static Transform[] Chair(Ctx c, Transform parent, float backTop, Color? fabricOverride = null)
        {
            var fabric = fabricOverride ?? c.Fabric;
            var frame = Palette.Charcoal;
            var legs = new Transform[4];
            int i = 0;
            foreach (var (x, z) in new[] { (0.25f, 1.75f), (1.75f, 1.75f), (0.25f, 0.25f), (1.75f, 0.25f) })
                legs[i++] = Box(parent, new Vector3(x, 0.85f, z), new Vector3(0.14f, 1.7f, 0.14f), frame, 0.5f, "Leg");
            var seat = Box(parent, new Vector3(1, 1.78f, 1), new Vector3(1.8f, 0.16f, 1.8f), Palette.Birch, 0.35f, "Seat");
            var pad = Box(seat, new Vector3(0, 0.12f, 0.04f), new Vector3(1.6f, 0.1f, 1.5f), fabric, 0.15f, "Pad");
            float backH = backTop - 1.9f;
            var back = Node(parent, "Back", new Vector3(1, 1.86f, 0.2f));
            back.localEulerAngles = new Vector3(backTop > 6 ? -0.8f : -6f, 0, 0); // tall backs stay upright so they stay in their footprint
            Box(back, new Vector3(0, backH * 0.5f + 0.15f, 0), new Vector3(1.7f, backH - 0.3f, 0.14f), fabric, 0.15f, "BackPanel");
            Box(back, new Vector3(-0.78f, backH * 0.5f, -0.02f), new Vector3(0.1f, backH, 0.1f), frame, 0.5f, "Post");
            Box(back, new Vector3(0.78f, backH * 0.5f, -0.02f), new Vector3(0.1f, backH, 0.1f), frame, 0.5f, "Post");
            if (backTop > 6)
            {
                // Executive extension: absurdly serious headrest and lumbar labels.
                Box(back, new Vector3(0, backH - 0.4f, 0.08f), new Vector3(1.2f, 0.6f, 0.2f), Palette.Charcoal, 0.6f, "Headrest");
                for (int k = 1; k < 4; k++)
                    Box(back, new Vector3(0, backH * k / 4f, 0.08f), new Vector3(1.5f, 0.08f, 0.04f), Palette.Chrome, 0.8f, "Rib");
            }
            return new[] { legs[0], legs[1], legs[2], legs[3], seat, back };
        }

        /// <summary>Sofa occupying [0,len]x[0,2], back along z = 0.</summary>
        static void SofaBody(Ctx c, Transform parent, int len, Color fabric)
        {
            var darker = fabric * 0.82f; darker.a = 1;
            foreach (var x in new[] { 0.3f, len - 0.3f })
                foreach (var z in new[] { 0.3f, 1.7f })
                    Cyl(parent, new Vector3(x, 0.15f, z), 0.09f, 0.3f, Palette.Charcoal);
            Box(parent, new Vector3(len * 0.5f, 0.65f, 1), new Vector3(len, 0.7f, 2), darker, 0.1f, "Base");
            Box(parent, new Vector3(len * 0.5f, 1.95f, 0.2f), new Vector3(len, 2.5f, 0.4f), darker, 0.1f, "BackFrame");
            Box(parent, new Vector3(0.22f, 1.35f, 1.05f), new Vector3(0.44f, 1.4f, 1.9f), fabric, 0.1f, "Arm");
            Box(parent, new Vector3(len - 0.22f, 1.35f, 1.05f), new Vector3(0.44f, 1.4f, 1.9f), fabric, 0.1f, "Arm");
            int n = Mathf.Max(1, Mathf.RoundToInt((len - 0.88f) / 1.05f));
            float w = (len - 0.88f) / n;
            for (int i = 0; i < n; i++)
            {
                float x = 0.44f + w * (i + 0.5f);
                Box(parent, new Vector3(x, 1.18f, 1.15f), new Vector3(w - 0.04f, 0.36f, 1.55f), fabric, 0.08f, "SeatCushion");
                Box(parent, new Vector3(x, 2.15f, 0.55f), new Vector3(w - 0.06f, 1.4f, 0.42f), fabric, 0.08f, "BackCushion", new Vector3(-10, 0, 0));
            }
        }

        static void Sofa(Ctx c, Transform p) => SofaBody(c, p, 4, c.Fabric);

        static void FusedSofa(Ctx c, Transform p)
        {
            SofaBody(c, p, 4, c.Fabric);
            var other = Node(p, "Conjoined", new Vector3(0, 0, 4));
            other.localEulerAngles = new Vector3(0, 90, 0);
            SofaBody(c, other, 4, c.Fabric);
            // The seam where two sofas became one.
            Ball(p, new Vector3(0.9f, 1.4f, 0.9f), new Vector3(1.3f, 0.8f, 1.3f), c.Fabric);
            for (int i = 0; i < 6; i++)
                Box(p, new Vector3(0.5f + i * 0.16f, 1.82f, 1.45f - i * 0.16f), new Vector3(0.05f, 0.04f, 0.22f), Palette.Linen, 0.2f, "Stitch", new Vector3(0, 45, 0));
        }

        static void Table(Ctx c, Transform p, int w, int d)
        {
            Box(p, new Vector3(w * 0.5f, 2.92f, d * 0.5f), new Vector3(w, 0.16f, d), Palette.Birch, 0.45f, "Top");
            Box(p, new Vector3(w * 0.5f, 2.74f, d * 0.5f), new Vector3(w - 0.4f, 0.2f, d - 0.4f), Palette.Charcoal, 0.4f, "Apron");
            float inset = 0.22f;
            var xs = w >= 5 ? new[] { inset, w * 0.5f, w - inset } : new[] { inset, w - inset };
            foreach (var x in xs)
                foreach (var z in new[] { inset, d - inset })
                    Box(p, new Vector3(x, 1.38f, z), new Vector3(0.14f, 2.76f, 0.14f), Palette.Chrome, 0.8f, "Leg");
            if (w >= 5)
            {
                // Agendas for the single-file meeting.
                for (int i = 0; i < 4; i++)
                    Box(p, new Vector3(0.7f + i * 1.2f, 3.02f, 0.5f), new Vector3(0.42f, 0.03f, 0.56f), Palette.Paper, 0.1f, "Agenda", new Vector3(0, (i % 2 == 0 ? 6 : -4), 0));
            }
            else
            {
                Cyl(p, new Vector3(w * 0.5f - 0.5f, 3.1f, d * 0.5f), 0.12f, 0.2f, Palette.Paper); // mug
                Box(p, new Vector3(w * 0.5f + 0.4f, 3.02f, d * 0.5f + 0.1f), new Vector3(0.7f, 0.03f, 0.5f), Palette.Paper, 0.1f, "Brochure", new Vector3(0, 12, 0));
            }
        }

        static void Cabinet(Ctx c, Transform p)
        {
            Box(p, new Vector3(1, 0.05f, 0.5f), new Vector3(1.9f, 0.1f, 0.9f), Palette.Charcoal, 0.3f, "Plinth");
            Box(p, new Vector3(1, 1.65f, 0.5f), new Vector3(2, 3.1f, 1), Palette.Laminate, 0.35f, "Body");
            for (int i = 0; i < 3; i++)
            {
                float y = 0.62f + i * 1.0f;
                Box(p, new Vector3(1, y, 1.0f), new Vector3(1.84f, 0.9f, 0.06f), Palette.PaperDark, 0.3f, "Drawer");
                Box(p, new Vector3(1, y + 0.2f, 1.06f), new Vector3(0.5f, 0.06f, 0.06f), Palette.Chrome, 0.85f, "Handle");
            }
        }

        static void Lamp(Ctx c, Transform p, Vector3 centre, float radialScale, float heightScale)
        {
            var g = Node(p, "Lamp", centre);
            g.localScale = new Vector3(radialScale, heightScale, radialScale);
            Cyl(g, new Vector3(0, 0.06f, 0), 0.35f, 0.12f, Palette.Charcoal, 0.6f);
            Cyl(g, new Vector3(0, 2.75f, 0), 0.04f, 5.3f, Palette.Chrome, 0.85f);
            Cone(g, new Vector3(0, 5.9f, 0), 0.45f, 0.28f, 1.0f, Palette.Lit(Palette.Linen, 0.1f));
            Cone(g, new Vector3(0, 5.85f, 0), 0.43f, 0.26f, 0.98f, Palette.Emissive(Palette.Glow)).localScale = new Vector3(-1, 0.98f, 1);
            var glow = Mesh(g, "Glow", MeshKit.Disc, Palette.Additive(new Color(1f, 0.85f, 0.6f, 0.5f)), new Vector3(0, 5.38f, 0), new Vector3(0.9f, 1, 0.9f), new Vector3(180, 0, 0));
            glow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Plant(Ctx c, Transform p)
        {
            Cone(p, new Vector3(0.5f, 0.5f, 0.5f), 0.3f, 0.4f, 1.0f, Palette.Lit(Palette.Terracotta, 0.2f));
            Cyl(p, new Vector3(0.5f, 0.98f, 0.5f), 0.36f, 0.04f, Palette.Walnut * 0.6f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51f + (float)c.Rng.NextDouble() * 15;
                var leaf = Ball(p, new Vector3(0.5f, 1.7f + (i % 3) * 0.35f, 0.5f), new Vector3(0.28f, 1.1f, 0.12f), i % 2 == 0 ? Palette.Leaf : Palette.LeafDark);
                leaf.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(28 + (i % 3) * 8, 0, 0);
                leaf.localPosition += leaf.localRotation * new Vector3(0, 0, 0.12f);
            }
        }

        // ------------------------------------------------------------------ signature strange furniture

        /// <summary>Chair (2x2) ↔ stepladder (1x3). Hinged sections reconfigure in sequence.</summary>
        static void ChairLadder(Ctx c, Transform p)
        {
            var v = c.View;
            var parts = Chair(c, p, 3.4f, Palette.FabricMustard);
            const float H = 7f;
            float railAngle = Mathf.Atan2(1.1f, H) * Mathf.Rad2Deg;
            float railLen = Mathf.Sqrt(H * H + 1.1f * 1.1f) / 1.7f;
            // Legs → rails (front pair leans back, rear pair leans forward to the A-frame apex).
            v.Part(parts[0]).To(1, new Vector3(0.1f, H * 0.5f, 0.75f), new Vector3(railAngle, 0, 0), new Vector3(1, railLen, 1)).Timing(0.25f, 0.7f);
            v.Part(parts[1]).To(1, new Vector3(0.9f, H * 0.5f, 0.75f), new Vector3(railAngle, 0, 0), new Vector3(1, railLen, 1)).Timing(0.3f, 0.7f);
            v.Part(parts[2]).To(1, new Vector3(0.1f, H * 0.5f, 2.25f), new Vector3(-railAngle, 0, 0), new Vector3(1, railLen, 1)).Timing(0.35f, 0.7f);
            v.Part(parts[3]).To(1, new Vector3(0.9f, H * 0.5f, 2.25f), new Vector3(-railAngle, 0, 0), new Vector3(1, railLen, 1)).Timing(0.4f, 0.7f);
            // Seat → top platform.
            v.Part(parts[4]).To(1, new Vector3(0.5f, H - 0.1f, 1.5f), Vector3.zero, new Vector3(0.5f, 1, 0.45f)).Timing(0f, 0.8f).Hop = 1.5f;
            // Back folds away flat under the platform.
            v.Part(parts[5]).To(1, new Vector3(0.5f, H - 0.35f, 1.5f), new Vector3(-90, 0, 0), new Vector3(0.5f, 0.4f, 1)).Timing(0.1f, 0.6f);
            // Steps emerge one by one.
            for (int i = 0; i < 4; i++)
            {
                float y = 1.4f * (i + 1);
                float z = 0.2f + 1.1f * (y / H) + 0.12f;
                var step = Box(p, new Vector3(1, 1.8f, 1), new Vector3(0.78f, 0.1f, 0.34f), Palette.Birch, 0.4f, "Step");
                Box(step, new Vector3(0, 0.06f, 0.1f), new Vector3(0.7f, 0.02f, 0.08f), Palette.Accent, 0.2f, "Grip");
                v.Part(step).Hidden(0).To(1, new Vector3(0.5f, y, z), Vector3.zero, Vector3.one).Timing(0.7f + i * 0.12f, 0.35f).Overshoot = true;
            }
            var label = Box(p, new Vector3(1, 1.5f, 1.86f), new Vector3(0.6f, 0.2f, 0.02f), Palette.Accent, 0.2f, "WarningLabel");
            v.Part(label).To(1, new Vector3(0.5f, 2.2f, 0.4f), new Vector3(railAngle, 0, 0), new Vector3(0.9f, 1, 1)).Timing(0.3f, 0.6f);
            v.TransformSound = SfxId.Fold;
        }

        /// <summary>Upright cabinet (4x1) ↔ deployed bed (4x7). The bed swings down on a hinge, then its legs unfold.</summary>
        static void MurphyBed(Ctx c, Transform p)
        {
            var v = c.View;
            Box(p, new Vector3(0.1f, 4, 0.5f), new Vector3(0.2f, 8, 1), Palette.Laminate, 0.35f, "Side");
            Box(p, new Vector3(3.9f, 4, 0.5f), new Vector3(0.2f, 8, 1), Palette.Laminate, 0.35f, "Side");
            Box(p, new Vector3(2, 7.9f, 0.5f), new Vector3(4, 0.2f, 1), Palette.Laminate, 0.35f, "Top");
            Box(p, new Vector3(2, 4, 0.05f), new Vector3(3.6f, 7.8f, 0.1f), Palette.PaperDark, 0.2f, "BackPanel");
            Box(p, new Vector3(2, 7.6f, 0.95f), new Vector3(3.2f, 0.3f, 0.04f), Palette.Charcoal, 0.3f, "Plaque");

            var hinge = Node(p, "Hinge", new Vector3(2, 0.6f, 0.8f));
            var bed = Node(hinge, "Bed", Vector3.zero);
            Box(bed, new Vector3(0, 0, 3.05f), new Vector3(3.6f, 0.45f, 6.1f), Palette.Laminate, 0.35f, "Frame");
            Box(bed, new Vector3(0, 0.45f, 3.05f), new Vector3(3.4f, 0.5f, 5.9f), Palette.Linen, 0.1f, "Mattress");
            Box(bed, new Vector3(0, 0.7f, 0.8f), new Vector3(2.6f, 0.2f, 0.9f), Palette.Paper, 0.1f, "Pillow");
            Box(bed, new Vector3(0, 0.74f, 3.9f), new Vector3(3.5f, 0.12f, 4.2f), c.Fabric, 0.1f, "Blanket");
            // The underside doubles as cabinet doors when stowed.
            Box(bed, new Vector3(-0.9f, -0.26f, 3.05f), new Vector3(1.7f, 0.05f, 5.9f), Palette.PaperDark, 0.3f, "Door");
            Box(bed, new Vector3(0.9f, -0.26f, 3.05f), new Vector3(1.7f, 0.05f, 5.9f), Palette.PaperDark, 0.3f, "Door");
            Box(bed, new Vector3(-0.15f, -0.3f, 3.8f), new Vector3(0.08f, 0.06f, 0.8f), Palette.Chrome, 0.85f, "Handle");
            Box(bed, new Vector3(0.15f, -0.3f, 3.8f), new Vector3(0.08f, 0.06f, 0.8f), Palette.Chrome, 0.85f, "Handle");
            foreach (var x in new[] { -1.5f, 1.5f })
            {
                var legPivot = Node(bed, "LegPivot", new Vector3(x, -0.2f, 5.9f));
                Box(legPivot, new Vector3(0, -0.2f, 0), new Vector3(0.14f, 0.4f, 0.14f), Palette.Chrome, 0.85f, "Leg");
                legPivot.localEulerAngles = new Vector3(-90, 0, 0);
                v.Part(legPivot).To(1, legPivot.localPosition, Vector3.zero).Timing(1.25f, 0.35f).Overshoot = true;
            }
            hinge.localEulerAngles = new Vector3(-90, 0, 0);
            var h = v.Part(hinge).To(1, hinge.localPosition, Vector3.zero).Timing(0.15f, 1.1f);
            h.Overshoot = true;
            v.TransformSound = SfxId.Hydraulic;
        }

        /// <summary>Loveseat (3x2) ↔ seven-segment sofa (7x1). Gains segments and little legs.</summary>
        static void Centipede(Ctx c, Transform p)
        {
            var v = c.View;
            var fabric = Palette.FabricRust;
            var darker = fabric * 0.8f; darker.a = 1;
            for (int i = 0; i < 7; i++)
            {
                var seg = Node(p, "Segment" + i, new Vector3(i < 3 ? i + 0.5f : 2.5f, 0, 0));
                Box(seg, new Vector3(0, 0.62f, 1), new Vector3(1, 0.62f, 2), darker, 0.1f, "Base");
                Box(seg, new Vector3(0, 1.12f, 1.15f), new Vector3(0.96f, 0.36f, 1.6f), fabric, 0.08f, "Seat");
                Box(seg, new Vector3(0, 1.95f, 0.3f), new Vector3(0.98f, 2.2f, 0.5f), darker, 0.1f, "Back");
                Box(seg, new Vector3(0, 2.1f, 0.62f), new Vector3(0.9f, 1.3f, 0.36f), fabric, 0.08f, "BackCushion", new Vector3(-10, 0, 0));
                for (int k = 0; k < 3; k++)
                {
                    var leg = Node(seg, "Leg", new Vector3(-0.3f + k * 0.3f, 0.32f, 1.75f - k * 0.7f));
                    Box(leg, new Vector3(0, -0.16f, 0), new Vector3(0.08f, 0.32f, 0.08f), Palette.Charcoal, 0.5f, "LegMesh");
                    v.Part(leg).Timing(0.1f + i * 0.12f, 0.9f).Wiggle = true;
                }
                var pa = v.Part(seg);
                if (i >= 3) pa.Hidden(0, new Vector3(2.5f, 0, 0));
                pa.To(1, new Vector3(i + 0.5f, 0, 0), Vector3.zero, new Vector3(1, 0.88f, 0.5f)).Timing(0.1f + i * 0.12f, 0.6f);
                if (i >= 3) pa.Poses[1].Scale = new Vector3(1, 0.88f, 0.5f);
            }
            var armL = Box(p, new Vector3(0.08f, 1.3f, 1.0f), new Vector3(0.16f, 1.3f, 1.9f), fabric, 0.1f, "Arm");
            v.Part(armL).To(1, new Vector3(0.08f, 1.15f, 0.5f), Vector3.zero, new Vector3(1, 0.88f, 0.5f)).Timing(0, 0.5f);
            var armR = Box(p, new Vector3(2.92f, 1.3f, 1.0f), new Vector3(0.16f, 1.3f, 1.9f), fabric, 0.1f, "Arm");
            v.Part(armR).To(1, new Vector3(6.92f, 1.15f, 0.5f), Vector3.zero, new Vector3(1, 0.88f, 0.5f)).Timing(0.1f, 0.95f);
            v.TransformSound = SfxId.Servo;
        }

        /// <summary>An innocent cabinet whose single drawer telescopes out six cells.</summary>
        static void InfiniteDrawer(Ctx c, Transform p)
        {
            var v = c.View;
            Box(p, new Vector3(1.5f, 0.06f, 0.5f), new Vector3(2.9f, 0.12f, 0.9f), Palette.Charcoal, 0.3f, "Plinth");
            Box(p, new Vector3(1.5f, 1.85f, 0.45f), new Vector3(3, 3.5f, 0.9f), Palette.Laminate, 0.35f, "Body");
            Box(p, new Vector3(0.5f, 2.6f, 0.92f), new Vector3(0.9f, 1.4f, 0.05f), Palette.PaperDark, 0.3f, "Door");
            Box(p, new Vector3(2.5f, 2.6f, 0.92f), new Vector3(0.9f, 1.4f, 0.05f), Palette.PaperDark, 0.3f, "Door");
            Box(p, new Vector3(1.5f, 3.45f, 0.93f), new Vector3(0.9f, 0.18f, 0.04f), Palette.Charcoal, 0.3f, "Label");
            const int n = 6;
            for (int k = 0; k < n; k++)
            {
                float shrink = 1 - k * 0.035f;
                var seg = Node(p, "DrawerSeg" + k, new Vector3(1.5f, 1.25f, 0.45f));
                Box(seg, Vector3.zero, new Vector3(0.88f * shrink, 0.8f * shrink, 0.95f), Palette.PaperDark * (k % 2 == 0 ? 1f : 0.93f) + Color.black, 0.3f, "Shell");
                Box(seg, new Vector3(0, 0.41f * shrink, 0), new Vector3(0.9f * shrink, 0.03f, 0.97f), Palette.Chrome, 0.8f, "Rail");
                if (k == n - 1)
                {
                    Box(seg, new Vector3(0, 0, 0.49f), new Vector3(0.96f, 0.88f, 0.06f), Palette.PaperDark, 0.3f, "Front");
                    Box(seg, new Vector3(0, 0.15f, 0.55f), new Vector3(0.4f, 0.06f, 0.06f), Palette.Chrome, 0.85f, "Handle");
                    Box(seg, new Vector3(0, -0.18f, 0.53f), new Vector3(0.5f, 0.12f, 0.02f), Palette.Paper, 0.1f, "Card");
                }
                // Closed: every segment nests inside the cabinet. Open: segment k reaches cell row k+1.
                v.Part(seg).To(1, new Vector3(1.5f, 1.25f, 1.5f + k), Vector3.zero, Vector3.one).Timing(0.2f + k * 0.18f, 1.2f - k * 0.08f);
            }
            v.TransformSound = SfxId.Slide;
        }

        /// <summary>A chair that contains its own smaller selves (2x2) ↔ the four chairs in a row (4x1).</summary>
        static void RecursiveChair(Ctx c, Transform p)
        {
            var v = c.View;
            float[] packedScale = { 1f, 0.6f, 0.36f, 0.216f };
            float[] rowScale = { 0.5f, 0.42f, 0.34f, 0.26f };
            float y = 0, offset = 0;
            for (int i = 0; i < 4; i++)
            {
                var g = Node(p, "Chair" + i, Vector3.zero);
                Chair(c, g, 3.4f, Palette.FabricBlue);
                float s = packedScale[i];
                if (i > 0) { offset += (packedScale[i - 1] - s); y += 1.95f * packedScale[i - 1]; }
                g.localPosition = new Vector3(offset, y, offset);
                g.localScale = Vector3.one * s;
                float rs = rowScale[i];
                var pa = v.Part(g).To(1, new Vector3(i + (1 - 2 * rs) * 0.5f, 0, (1 - 2 * rs) * 0.5f), Vector3.zero, Vector3.one * rs);
                pa.Timing(0.1f + (3 - i) * 0.22f, 0.55f);
                pa.Hop = 1.2f;
            }
            v.TransformSound = SfxId.Pop;
        }

        /// <summary>A small plant (1x1) that, when watered, fills 2x2 and grows to the ceiling of the catalogue.</summary>
        static void SuspiciousPlant(Ctx c, Transform p)
        {
            var v = c.View;
            Cone(p, new Vector3(0.5f, 0.5f, 0.5f), 0.3f, 0.4f, 1.0f, Palette.Lit(Palette.Terracotta, 0.2f));
            Cyl(p, new Vector3(0.5f, 0.98f, 0.5f), 0.36f, 0.04f, Palette.Walnut * 0.6f);
            Box(p, new Vector3(0.75f, 1.2f, 0.75f), new Vector3(0.22f, 0.14f, 0.02f), Palette.Paper, 0.1f, "Tag", new Vector3(0, 45, 0));
            var stalk = Cyl(p, new Vector3(0.5f, 1.6f, 0.5f), 0.05f, 1.2f, Palette.LeafDark);
            v.Part(stalk).To(1, new Vector3(0.8f, 4.3f, 0.8f), new Vector3(4, 0, -4), new Vector3(0.18f, 6.6f, 0.18f)).Timing(0, 1.3f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 47f;
                var dormantPos = new Vector3(0.5f, 1.5f + (i % 4) * 0.25f, 0.5f) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.12f);
                var leaf = Ball(p, dormantPos, new Vector3(0.22f, 0.8f, 0.1f), i % 2 == 0 ? Palette.Leaf : Palette.LeafDark);
                leaf.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(32, 0, 0);
                float h = 2.2f + i * 0.45f;
                var grownPos = new Vector3(1f, h, 1f) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.2f + (i % 3) * 0.12f);
                v.Part(leaf).To(1, grownPos, (Quaternion.Euler(0, a, 0) * Quaternion.Euler(42, 0, 0)).eulerAngles, new Vector3(0.45f, 1.3f, 0.2f))
                    .Timing(0.25f + i * 0.07f, 0.8f).Overshoot = true;
            }
            v.TransformSound = SfxId.Grow;
        }

        // ------------------------------------------------------------------ wall pieces

        static void WallShelf(Ctx c, Transform p)
        {
            Box(p, new Vector3(1.5f, 0.3f, 0.45f), new Vector3(3, 0.14f, 0.9f), Palette.Birch, 0.4f, "Board");
            foreach (var x in new[] { 0.5f, 2.5f })
                Box(p, new Vector3(x, 0.2f, 0.3f), new Vector3(0.1f, 0.35f, 0.6f), Palette.Charcoal, 0.5f, "Bracket");
            Cyl(p, new Vector3(0.6f, 0.75f, 0.45f), 0.16f, 0.75f, Palette.FabricTeal, 0.6f);
            Box(p, new Vector3(1.5f, 0.52f, 0.45f), new Vector3(0.7f, 0.3f, 0.5f), Palette.FabricRust, 0.2f, "Books");
            Box(p, new Vector3(1.5f, 0.78f, 0.45f), new Vector3(0.6f, 0.22f, 0.45f), Palette.FabricMustard, 0.2f, "Books", new Vector3(0, 8, 0));
            Ball(p, new Vector3(2.4f, 0.6f, 0.45f), new Vector3(0.5f, 0.5f, 0.5f), Palette.Chrome);
        }

        static void Painting(Ctx c, Transform p)
        {
            Box(p, new Vector3(1.5f, 1.2f, 0.06f), new Vector3(3, 2.4f, 0.12f), Palette.Charcoal, 0.4f, "Frame");
            Box(p, new Vector3(1.5f, 1.2f, 0.13f), new Vector3(2.7f, 2.1f, 0.02f), Palette.Paper, 0.1f, "Canvas");
            Mesh(p, "Sun", MeshKit.Disc, Palette.Lit(Palette.Accent, 0.1f), new Vector3(1.0f, 1.45f, 0.15f), new Vector3(1.0f, 1, 1.0f), new Vector3(-90, 0, 0));
            Box(p, new Vector3(1.9f, 0.85f, 0.15f), new Vector3(1.3f, 0.5f, 0.02f), Palette.Corporate, 0.1f, "Block");
            Box(p, new Vector3(2.2f, 1.6f, 0.15f), new Vector3(0.3f, 0.9f, 0.02f), Palette.FabricMustard, 0.1f, "Block");
        }

        static void WallPlant(Ctx c, Transform p)
        {
            Box(p, new Vector3(1, 2.3f, 0.35f), new Vector3(1.8f, 0.6f, 0.7f), Palette.Laminate, 0.35f, "Planter");
            for (int i = 0; i < 9; i++)
            {
                float x = 0.3f + i * 0.18f;
                var leaf = Ball(p, new Vector3(x, 1.6f - (i % 3) * 0.45f, 0.5f), new Vector3(0.22f, 1.1f, 0.1f), i % 2 == 0 ? Palette.Leaf : Palette.LeafDark);
                leaf.localEulerAngles = new Vector3(-12, 0, (i % 2 == 0 ? 10 : -10));
            }
        }

        static void WallClock(Ctx c, Transform p)
        {
            Cyl(p, new Vector3(1, 1, 0.05f), 0.98f, 0.1f, Palette.Charcoal, 0.5f, new Vector3(90, 0, 0));
            Cyl(p, new Vector3(1, 1, 0.12f), 0.88f, 0.04f, Palette.Paper, 0.2f, new Vector3(90, 0, 0));
            for (int i = 0; i < 13; i++)
            {
                float a = i / 13f * 360f;
                var tick = Node(p, "Tick", new Vector3(1, 1, 0.15f));
                tick.localEulerAngles = new Vector3(0, 0, -a);
                Box(tick, new Vector3(0, 0.72f, 0), new Vector3(0.05f, 0.16f, 0.02f), Palette.Ink, 0.2f, "TickMark");
            }
            var hour = Node(p, "HourHand", new Vector3(1, 1, 0.17f));
            Box(hour, new Vector3(0, 0.25f, 0), new Vector3(0.07f, 0.5f, 0.02f), Palette.Ink, 0.2f, "Hand");
            var minute = Node(p, "MinuteHand", new Vector3(1, 1, 0.19f));
            Box(minute, new Vector3(0, 0.36f, 0), new Vector3(0.04f, 0.72f, 0.02f), Palette.Accent, 0.2f, "Hand");
            var hands = p.gameObject.AddComponent<ClockHands>();
            hands.Hour = hour; hands.Minute = minute;
        }

        static void WallChair(Ctx c, Transform p)
        {
            Chair(c, p, 3.4f, Palette.FabricBlue);
            foreach (var x in new[] { 0.4f, 1.6f })
                Box(p, new Vector3(x, 2.6f, 0.05f), new Vector3(0.3f, 0.5f, 0.1f), Palette.Chrome, 0.8f, "WallBracket");
        }
    }

    /// <summary>A 13-hour clock keeps its own time.</summary>
    public sealed class ClockHands : MonoBehaviour
    {
        public Transform Hour, Minute;
        void Update()
        {
            float t = Time.time;
            Minute.localEulerAngles = new Vector3(0, 0, -t * 6f);
            Hour.localEulerAngles = new Vector3(0, 0, -t * 6f / 13f - 40f);
        }
    }
}
