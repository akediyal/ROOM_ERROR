using System.Collections.Generic;
using RoomError.Logic;
using UnityEngine;

namespace RoomError
{
    /// <summary>
    /// World-space additions that make the player's room "wrong": floating fluorescent panels that hum (spatial audio),
    /// floor tape and stencils, corporate signage on detected walls, dust and low fog, and impossible props.
    /// Everything is placed in 3D, so walking around changes how it looks. Strangeness escalates per round.
    /// </summary>
    public sealed class AnomalyEnvironment : MonoBehaviour
    {
        ARServices ar;
        Vector3 localOrigin; // player's start point on the floor, in this (room-anchored) transform's space
        Vector3 origin => transform.TransformPoint(localOrigin);
        float floorY => origin.y;
        readonly List<FluoroPanel> panels = new List<FluoroPanel>();
        readonly List<WorldText> signs = new List<WorldText>();
        readonly List<string> signClean = new List<string>();
        readonly List<Transform> fog = new List<Transform>();
        readonly List<Material> fogMats = new List<Material>();
        ParticleSystem dust;
        readonly System.Random rng = new System.Random();
        float strangeness, nextClunk = 12f;
        int propsSpawned;
        bool blackout;

        static readonly string[] signTexts =
        {
            "PLEASE REMAIN IN THE SHOWROOM", "AISLE 0", "THIS ROOM HAS BEEN OPTIMISED", "EXIT →",
            "STAFF ONLY", "YOU ARE HERE", "ALL ITEMS ARE WHERE THEY WERE", "SPACE AVAILABLE: 0 M²",
        };

        public static AnomalyEnvironment Create(Transform parent, ARServices ar, Vector3 playerFloorPos, float floorY)
        {
            var go = new GameObject("AnomalyEnvironment");
            go.transform.SetParent(parent, false);
            var env = go.AddComponent<AnomalyEnvironment>();
            env.ar = ar; env.localOrigin = env.transform.InverseTransformPoint(new Vector3(playerFloorPos.x, floorY, playerFloorPos.z));
            env.Build();
            return env;
        }

        void Build()
        {
            var f = new Vector3(origin.x, floorY, origin.z);
            // YOU ARE HERE ring around the starting position.
            var ring = MakeMesh("YouAreHere", MeshKit.Ring, Palette.Unlit(new Color(1f, 0.85f, 0.2f, 0.8f)), f + Vector3.up * 0.004f, new Vector3(0.38f, 1, 0.38f));
            var yah = WorldText.Create(transform, "YOU ARE HERE", 0.06f, new Color(1f, 0.85f, 0.2f, 0.9f), null, 0.6f);
            yah.transform.position = f + new Vector3(0, 0.005f, -0.48f);
            yah.transform.rotation = Quaternion.Euler(90, 0, 0);

            // Aisle tape: a long hazard-tape rectangle on the floor, oriented to the player's initial facing.
            var fwd = ar.CameraFlatForward;
            var right = Vector3.Cross(Vector3.up, fwd);
            var tape = Palette.UnlitInstance(Color.white, Sprites.Stripes(Palette.Warning, Palette.Ink, 32));
            tape.SetTextureScale("_BaseMap", new Vector2(14, 1));
            for (int s = -1; s <= 1; s += 2)
            {
                var strip = MakeMesh("AisleTape", MeshKit.Quad, tape, f + right * (0.75f * s) + fwd * 1.4f + Vector3.up * 0.003f, new Vector3(0.06f, 1, 2.6f));
                strip.rotation = Quaternion.LookRotation(fwd);
            }
            var stencil = WorldText.Create(transform, "AISLE 0", 0.18f, new Color(0.95f, 0.95f, 0.9f, 0.55f), null, 1.2f);
            stencil.transform.position = f + fwd * 2.2f + Vector3.up * 0.004f;
            stencil.transform.rotation = Quaternion.Euler(90, Quaternion.LookRotation(fwd).eulerAngles.y, 0);

            // Dust motes.
            var dgo = new GameObject("Dust");
            dgo.transform.SetParent(transform, false);
            dgo.transform.position = f + Vector3.up * 1.2f;
            dust = dgo.AddComponent<ParticleSystem>();
            var main = dust.main;
            main.startLifetime = 9f; main.startSpeed = 0.02f; main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.02f);
            main.startColor = new Color(1f, 0.97f, 0.85f, 0.5f); main.maxParticles = 220; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(6, 2.2f, 6);
            var em = dust.emission; em.rateOverTime = 4;
            var noise = dust.noise; noise.enabled = true; noise.strength = 0.03f; noise.frequency = 0.3f;
            var col = dust.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var pr = dgo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = Palette.UnlitInstance(Color.white, Sprites.Glow(), true);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Low fog sheets.
            var glow = Sprites.Glow(64);
            for (int i = 0; i < 4; i++)
            {
                var m = Palette.UnlitInstance(new Color(0.92f, 0.92f, 0.86f, 0), glow);
                m.renderQueue = 3050;
                var q = MakeMesh("Fog", MeshKit.Quad, m, f + new Vector3((float)rng.NextDouble() * 3 - 1.5f, 0.06f + i * 0.05f, (float)rng.NextDouble() * 3 - 1.5f), new Vector3(3.5f, 1, 3.5f));
                fog.Add(q); fogMats.Add(m);
            }

            SetRound(1);
        }

        Transform MakeMesh(string name, Mesh mesh, Material m, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>Escalate: more lights, more fog, more signage, impossible props from round 3.</summary>
        public void SetRound(int round)
        {
            strangeness = Mathf.Clamp01((round - 1) / 5f);
            int wantPanels = Mathf.Min(6, 1 + round);
            while (panels.Count < wantPanels) AddPanel(panels.Count);
            foreach (var p in panels) p.FlickerChance = 0.02f + strangeness * 0.25f;
            var em = dust.emission; em.rateOverTime = 4 + strangeness * 22;

            // Signs on detected walls (or free-standing if there are none).
            int wantSigns = Mathf.Min(5, 1 + round / 2 + 1);
            var walls = new List<UnityEngine.XR.ARFoundation.ARPlane>(ar.VerticalPlanes());
            while (signs.Count < wantSigns)
            {
                int i = signs.Count;
                string text = signTexts[(i * 3 + round) % signTexts.Length];
                var sign = WorldText.Create(transform, text, 0.12f, Palette.Paper, Palette.Corporate, 1.1f);
                if (walls.Count > 0)
                {
                    var w = walls[i % walls.Count];
                    var n = Vector3.ProjectOnPlane(w.normal, Vector3.up).normalized;
                    var c = w.center;
                    var tangent = Vector3.Cross(Vector3.up, n);
                    sign.transform.position = new Vector3(c.x, floorY + 1.55f + (i % 2) * 0.3f, c.z) + n * 0.01f + tangent * ((i / walls.Count) * 0.9f - 0.3f);
                    sign.transform.rotation = Quaternion.LookRotation(-n);
                }
                else
                {
                    float a = (i * 137f + 40f) * Mathf.Deg2Rad;
                    var p = new Vector3(origin.x + Mathf.Cos(a) * 2.0f, floorY + 1.2f, origin.z + Mathf.Sin(a) * 2.0f);
                    sign.transform.position = p;
                    var toO = new Vector3(origin.x, p.y, origin.z) - p;
                    sign.transform.rotation = Quaternion.LookRotation(-toO.normalized);
                    MakeMesh("SignPost", MeshKit.Cylinder, Palette.Lit(Palette.Chrome, 0.8f), new Vector3(p.x, floorY + 0.55f, p.z), new Vector3(0.03f, 1.1f, 0.03f));
                }
                signs.Add(sign); signClean.Add(text);
            }
            for (int i = 0; i < signs.Count; i++)
            {
                if (strangeness <= 0.2f) continue;
                var g = signs[i].Text.GetComponent<GlitchText>();
                if (g == null) g = signs[i].Text.gameObject.AddComponent<GlitchText>();
                g.Clean = signClean[i];
                g.Amount = strangeness * 0.6f;
                g.Rate = 0.05f + strangeness * 0.2f;
            }

            if (round >= 3 && propsSpawned < round - 2) SpawnImpossibleProp(propsSpawned++);
        }

        void AddPanel(int i)
        {
            float ang = i * 2.399f; // golden angle spiral around the player
            float rad = 0.6f + 0.55f * Mathf.Sqrt(i + 1);
            var fwd = ar.CameraFlatForward;
            var dir = Quaternion.Euler(0, ang * Mathf.Rad2Deg, 0) * fwd;
            float y = Mathf.Max(floorY + 2.35f, ar.CameraPos.y + 0.75f);
            var pos = new Vector3(origin.x, y, origin.z) + dir * rad;
            var go = new GameObject("Fluorescent" + i);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(fwd);
            var p = go.AddComponent<FluoroPanel>();
            p.Build();
            panels.Add(p);
        }

        /// <summary>Furniture that has become spatially impossible. Decorative: not part of the search.</summary>
        void SpawnImpossibleProp(int index)
        {
            var fwd = ar.CameraFlatForward;
            var right = Vector3.Cross(Vector3.up, fwd);
            float S = FurnitureCatalog.LifeSizeMetresPerUnit;
            switch (index % 4)
            {
                case 0:
                {
                    // A chair on the ceiling.
                    var v = FurnitureBuilder.Build(FurnitureKind.Chair, transform, 99);
                    v.SetCollidersEnabled(false);
                    v.transform.localScale = Vector3.one * S;
                    v.transform.position = new Vector3(origin.x, floorY + 2.5f, origin.z) + fwd * 1.2f - right * 0.6f;
                    v.transform.rotation = Quaternion.LookRotation(-fwd) * Quaternion.Euler(0, 0, 180);
                    break;
                }
                case 1:
                {
                    // A door frame to nowhere with an EXIT sign above it.
                    var g = new GameObject("DoorToNowhere").transform;
                    g.SetParent(transform, false);
                    g.position = new Vector3(origin.x, floorY, origin.z) - fwd * 1.6f + right * 0.8f;
                    g.rotation = Quaternion.LookRotation(fwd);
                    var frame = Palette.Lit(Palette.Laminate, 0.3f);
                    Box(g, new Vector3(-0.45f, 1.0f, 0), new Vector3(0.06f, 2.0f, 0.1f), frame);
                    Box(g, new Vector3(0.45f, 1.0f, 0), new Vector3(0.06f, 2.0f, 0.1f), frame);
                    Box(g, new Vector3(0, 2.03f, 0), new Vector3(0.96f, 0.06f, 0.1f), frame);
                    var exit = WorldText.Create(g, "EXIT", 0.1f, new Color(0.4f, 1f, 0.5f), new Color(0.05f, 0.2f, 0.08f), 0.32f);
                    exit.transform.localPosition = new Vector3(0, 2.2f, -0.06f);
                    break;
                }
                case 2:
                {
                    // A sofa sinking into the floor.
                    var v = FurnitureBuilder.Build(FurnitureKind.Sofa, transform, 98);
                    v.SetCollidersEnabled(false);
                    v.transform.localScale = Vector3.one * S;
                    v.transform.position = new Vector3(origin.x, floorY - 0.35f, origin.z) + right * 1.8f;
                    v.transform.rotation = Quaternion.LookRotation(-right) * Quaternion.Euler(8, 0, 4);
                    break;
                }
                default:
                {
                    // A stack of identical chairs, taller than the room.
                    for (int k = 0; k < 9; k++)
                    {
                        var v = FurnitureBuilder.Build(FurnitureKind.Chair, transform, 97);
                        v.SetCollidersEnabled(false);
                        v.transform.localScale = Vector3.one * S;
                        v.transform.position = new Vector3(origin.x, floorY + k * 0.28f, origin.z) - right * 1.9f - fwd * 0.4f;
                        v.transform.rotation = Quaternion.Euler(0, k * 7f, 0);
                    }
                    break;
                }
            }
        }

        static void Box(Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var go = new GameObject("Frame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.ChamferBox(size, 0.01f);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        public void SetBlackout(bool on)
        {
            blackout = on;
            foreach (var p in panels) p.ForceOff = on;
        }

        public void FlickerAll() { foreach (var p in panels) p.Flicker(0.6f); }

        void Update()
        {
            for (int i = 0; i < fog.Count; i++)
            {
                fog[i].Rotate(0, Time.deltaTime * (3 + i), 0, Space.World);
                var c = fogMats[i].GetColor("_BaseColor");
                c.a = Mathf.MoveTowards(c.a, strangeness * 0.22f, Time.deltaTime * 0.05f);
                fogMats[i].SetColor("_BaseColor", c);
            }
            nextClunk -= Time.deltaTime;
            if (nextClunk <= 0)
            {
                nextClunk = Mathf.Lerp(40, 12, strangeness) + (float)rng.NextDouble() * 10;
                var behind = ar.CameraPos - ar.CameraFlatForward * (3 + (float)rng.NextDouble() * 3) + Vector3.Cross(Vector3.up, ar.CameraFlatForward) * ((float)rng.NextDouble() * 4 - 2);
                Sfx.PlayAt(SfxId.Clunk, behind, 0.5f + strangeness * 0.4f, 0.8f + (float)rng.NextDouble() * 0.3f);
            }
        }
    }

    /// <summary>A virtual fluorescent ceiling panel: emissive tube, soft halo, spatial hum, occasional flicker.</summary>
    public sealed class FluoroPanel : MonoBehaviour
    {
        public float FlickerChance = 0.02f;
        public bool ForceOff;
        MeshRenderer tube, halo;
        AudioSource hum;
        Material on, off;
        float flickerUntil, check;

        public void Build()
        {
            var frame = new GameObject("Frame");
            frame.transform.SetParent(transform, false);
            frame.AddComponent<MeshFilter>().sharedMesh = MeshKit.ChamferBox(new Vector3(0.34f, 0.05f, 1.22f), 0.01f);
            frame.AddComponent<MeshRenderer>().sharedMaterial = Palette.Lit(Palette.PaperDark, 0.3f);
            on = Palette.Emissive(Palette.Fluoro);
            off = Palette.Emissive(Palette.Hex("6A7076"));
            var t = new GameObject("Tube");
            t.transform.SetParent(transform, false);
            t.transform.localPosition = new Vector3(0, -0.03f, 0);
            t.AddComponent<MeshFilter>().sharedMesh = MeshKit.ChamferBox(new Vector3(0.28f, 0.015f, 1.16f), 0.005f);
            tube = t.AddComponent<MeshRenderer>();
            tube.sharedMaterial = on;
            tube.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var h = new GameObject("Halo");
            h.transform.SetParent(transform, false);
            h.transform.localPosition = new Vector3(0, -0.05f, 0);
            h.transform.localScale = new Vector3(1.0f, 1, 1.9f);
            h.AddComponent<MeshFilter>().sharedMesh = MeshKit.Quad;
            halo = h.AddComponent<MeshRenderer>();
            halo.sharedMaterial = Palette.UnlitInstance(new Color(0.85f, 0.95f, 1f, 0.22f), Sprites.Glow(), true);
            halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hum = Sfx.AttachHum(gameObject, 0.35f);
        }

        public void Flicker(float seconds) { flickerUntil = Time.time + seconds; }

        void Update()
        {
            check -= Time.deltaTime;
            if (check <= 0)
            {
                check = 1f;
                if (Random.value < FlickerChance) { Flicker(0.2f + Random.value * 0.6f); Sfx.PlayAt(SfxId.Flicker, transform.position, 0.5f); }
            }
            bool lit = !ForceOff && (Time.time > flickerUntil || Random.value > 0.5f);
            tube.sharedMaterial = lit ? on : off;
            halo.enabled = lit;
            hum.volume = lit ? 0.35f : 0.05f;
        }
    }
}
