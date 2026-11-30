using System.Collections.Generic;
using UnityEngine;

namespace RoomError
{
    /// <summary>The ROOM//ERROR catalogue palette and cached materials (one material per colour keeps SRP batching intact).</summary>
    public static class Palette
    {
        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        // Showroom colours: slightly faded, slightly too optimistic.
        public static readonly Color Paper = Hex("F2EEE6");
        public static readonly Color PaperDark = Hex("E2DCCF");
        public static readonly Color Ink = Hex("23272D");
        public static readonly Color InkSoft = Hex("5A616B");
        public static readonly Color Corporate = Hex("2F5DA8");
        public static readonly Color CorporateLight = Hex("8FB2E8");
        public static readonly Color Accent = Hex("E8592B");
        public static readonly Color Valid = Hex("3DDC84");
        public static readonly Color Invalid = Hex("FF4A4A");
        public static readonly Color Warning = Hex("F2C230");

        public static readonly Color Laminate = Hex("D9CDB8");
        public static readonly Color Birch = Hex("E0C49A");
        public static readonly Color Walnut = Hex("8A5E3C");
        public static readonly Color Chrome = Hex("B9BEC4");
        public static readonly Color Charcoal = Hex("3A3D42");
        public static readonly Color FabricTeal = Hex("6F8F8B");
        public static readonly Color FabricRust = Hex("B5654A");
        public static readonly Color FabricMustard = Hex("D2A33A");
        public static readonly Color FabricBlue = Hex("5A7BB5");
        public static readonly Color FabricSage = Hex("9DB08C");
        public static readonly Color Linen = Hex("EDE6D6");
        public static readonly Color Terracotta = Hex("C46B4A");
        public static readonly Color Leaf = Hex("4E8B4A");
        public static readonly Color LeafDark = Hex("2F6B3A");
        public static readonly Color Concrete = Hex("A7A39C");
        public static readonly Color Tape = Hex("EADFB4");
        public static readonly Color Glow = Hex("FFF3D6");
        public static readonly Color Fluoro = Hex("EAF6FF");

        static Material litBase, unlitBase, ghostBase;
        static readonly Dictionary<int, Material> lit = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> unlit = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> additive = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> opaqueUnlit = new Dictionary<int, Material>();
        static Material ghostValid, ghostInvalid, ghostNeutral;

        public static void Init()
        {
            if (litBase != null) return;
            litBase = Resources.Load<Material>("Materials/RE_Lit");
            unlitBase = Resources.Load<Material>("Materials/RE_Unlit");
            ghostBase = Resources.Load<Material>("Materials/RE_Ghost");
            if (litBase == null) litBase = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (unlitBase == null) unlitBase = new Material(Shader.Find("RoomError/Unlit"));
            if (ghostBase == null) ghostBase = new Material(Shader.Find("RoomError/Ghost"));
        }

        static int Key(Color c, float extra = 0) =>
            ((Color32)c).GetHashCode() * 31 + Mathf.RoundToInt(extra * 100);

        public static Material Lit(Color c, float smoothness = 0.3f, float metallic = 0f)
        {
            Init();
            int k = Key(c, smoothness + metallic * 3);
            if (lit.TryGetValue(k, out var m)) return m;
            m = new Material(litBase) { name = "Lit_" + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            lit[k] = m;
            return m;
        }

        public static Material Unlit(Color c)
        {
            Init();
            int k = Key(c);
            if (unlit.TryGetValue(k, out var m)) return m;
            m = new Material(unlitBase) { name = "Unlit_" + ColorUtility.ToHtmlStringRGBA(c) };
            m.SetColor("_BaseColor", c);
            unlit[k] = m;
            return m;
        }

        /// <summary>Unique lit material with a texture (board surface, hazard stripes).</summary>
        public static Material LitTextured(Texture tex, float smoothness = 0.2f)
        {
            Init();
            var m = new Material(litBase) { name = "LitTex_" + tex.name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        /// <summary>Opaque self-lit surface (lamp shades, fluorescent tubes).</summary>
        public static Material Emissive(Color c)
        {
            Init();
            int k = Key(c);
            if (opaqueUnlit.TryGetValue(k, out var m)) return m;
            m = new Material(unlitBase) { name = "Emissive_" + ColorUtility.ToHtmlStringRGB(c), renderQueue = 2000 };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            m.SetFloat("_ZWrite", 1);
            opaqueUnlit[k] = m;
            return m;
        }

        public static Material Additive(Color c)
        {
            Init();
            int k = Key(c);
            if (additive.TryGetValue(k, out var m)) return m;
            m = new Material(unlitBase) { name = "Add_" + ColorUtility.ToHtmlStringRGBA(c), renderQueue = 3100 };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_Cull", 0);
            additive[k] = m;
            return m;
        }

        /// <summary>Unique, mutable transparent unlit material (for things that fade).</summary>
        public static Material UnlitInstance(Color c, Texture tex = null, bool additiveBlend = false)
        {
            Init();
            var m = new Material(unlitBase);
            m.SetColor("_BaseColor", c);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (additiveBlend)
            {
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.renderQueue = 3100;
            }
            m.SetFloat("_Cull", 0);
            return m;
        }

        public static Material Ghost(bool? valid)
        {
            Init();
            if (valid == true) return ghostValid ??= MakeGhost(new Color(0.24f, 0.86f, 0.52f, 0.32f));
            if (valid == false) return ghostInvalid ??= MakeGhost(new Color(1f, 0.29f, 0.29f, 0.34f));
            return ghostNeutral ??= MakeGhost(new Color(0.56f, 0.70f, 0.91f, 0.30f));
        }

        static Material MakeGhost(Color c)
        {
            var m = new Material(ghostBase);
            m.SetColor("_BaseColor", c);
            return m;
        }
    }
}
