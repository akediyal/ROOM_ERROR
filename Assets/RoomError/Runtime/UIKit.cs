using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoomError
{
    public enum ButtonStyle { Primary, Secondary, Accent, Ghost }

    /// <summary>Code-built uGUI in the ROOM//ERROR "corporate planning software" style.</summary>
    public static class UIKit
    {
        static Font font;
        public static Font Font => font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Canvas MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.35f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Child rect inset to the device safe area (notches, rounded corners).</summary>
        public static RectTransform SafeArea(Transform canvas)
        {
            var rt = Rect(canvas, "SafeArea");
            Stretch(rt);
            rt.gameObject.AddComponent<SafeAreaFitter>();
            return rt;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }

        /// <summary>Position by an anchor point (0..1 on the parent) and a size in reference pixels.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Full-width strip anchored to the top or bottom.</summary>
        public static RectTransform Strip(RectTransform rt, bool top, float height, float offset = 0, float margin = 0)
        {
            rt.anchorMin = new Vector2(0, top ? 1 : 0);
            rt.anchorMax = new Vector2(1, top ? 1 : 0);
            rt.pivot = new Vector2(0.5f, top ? 1 : 0);
            rt.anchoredPosition = new Vector2(0, top ? -offset : offset);
            rt.sizeDelta = new Vector2(-margin * 2, height);
            return rt;
        }

        public static Image Panel(Transform parent, Color c, string name = "Panel")
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Rect(parent, "Label");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        public static Button Button(Transform parent, string text, Action onClick, ButtonStyle style = ButtonStyle.Secondary, int fontSize = 34)
        {
            var rt = Rect(parent, "Button " + text);
            var img = rt.gameObject.AddComponent<Image>();
            Color bg, fg;
            switch (style)
            {
                case ButtonStyle.Primary: bg = Palette.Corporate; fg = Palette.Paper; break;
                case ButtonStyle.Accent: bg = Palette.Accent; fg = Palette.Paper; break;
                case ButtonStyle.Ghost: bg = new Color(0.14f, 0.15f, 0.18f, 0.72f); fg = Palette.Paper; break;
                default: bg = Palette.Paper; fg = Palette.Ink; break;
            }
            img.color = bg;
            var b = rt.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white; colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f); colors.disabledColor = new Color(1, 1, 1, 0.35f);
            colors.fadeDuration = 0.05f;
            b.colors = colors;
            b.targetGraphic = img;
            if (style == ButtonStyle.Secondary)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.85f);
                o.effectDistance = new Vector2(2, -2);
            }
            var label = Label(rt, text, fontSize, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform, 8, 4, 8, 4);
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 16; label.resizeTextMaxSize = fontSize;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            b.onClick.AddListener(() =>
            {
                Sfx.Play(style == ButtonStyle.Primary || style == ButtonStyle.Accent ? SfxId.Confirm : SfxId.Click, 0.8f);
                onClick?.Invoke();
            });
            rt.gameObject.AddComponent<PressScale>();
            return b;
        }

        public static void SetButtonText(Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        /// <summary>Thin rule, the corporate divider.</summary>
        public static Image Rule(Transform parent, Color c, float thickness = 3)
        {
            var img = Panel(parent, c, "Rule");
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(0, thickness);
            return img;
        }

        // ------------------------------------------------------------------ text corruption

        static readonly Dictionary<char, string> lookalikes = new Dictionary<char, string>
        {
            { 'O', "0Ø" }, { 'E', "3Ǝ" }, { 'A', "4Λ" }, { 'I', "1|" }, { 'S', "5$" }, { 'T', "7⊤" },
            { 'R', "Я" }, { 'N', "И" }, { 'M', "Μ" }, { 'C', "(" }, { 'U', "Ü" },
        };

        /// <summary>Restrained text corruption: look-alike glyphs, a doubled word, a stray "//".</summary>
        public static string Corrupt(string s, float amount, System.Random rng)
        {
            if (amount <= 0 || string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length + 8);
            foreach (char ch in s)
            {
                if (lookalikes.TryGetValue(ch, out var alts) && rng.NextDouble() < amount * 0.35)
                    sb.Append(alts[rng.Next(alts.Length)]);
                else sb.Append(ch);
            }
            string r = sb.ToString();
            if (rng.NextDouble() < amount * 0.5)
            {
                var words = r.Split(' ');
                if (words.Length > 1)
                {
                    int i = rng.Next(words.Length);
                    words[i] = words[i] + " " + words[i];
                    r = string.Join(" ", words);
                }
            }
            if (rng.NextDouble() < amount * 0.3) r = r.Insert(rng.Next(r.Length), "//");
            return r;
        }
    }

    public sealed class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public void OnPointerDown(PointerEventData e) => transform.localScale = Vector3.one * 0.96f;
        public void OnPointerUp(PointerEventData e) => transform.localScale = Vector3.one;
    }

    public sealed class SafeAreaFitter : MonoBehaviour
    {
        Rect last;
        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == last || Screen.width == 0) return;
            last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Text that occasionally slips into a corrupted version of itself.</summary>
    public sealed class GlitchText : MonoBehaviour
    {
        public string Clean;
        public float Amount = 0.3f;
        public float Rate = 0.15f; // glitches per second
        Text text;
        float until;
        readonly System.Random rng = new System.Random();

        void Awake() { text = GetComponent<Text>(); if (string.IsNullOrEmpty(Clean)) Clean = text.text; }

        void Update()
        {
            if (Time.time < until) return;
            if (text.text != Clean) { text.text = Clean; until = Time.time + 0.4f; return; }
            if (UnityEngine.Random.value < Rate * Time.deltaTime * 6)
            {
                text.text = UIKit.Corrupt(Clean, Amount + 0.3f, rng);
                until = Time.time + 0.08f + UnityEngine.Random.value * 0.15f;
            }
        }
    }

    /// <summary>Toasts and award pop-ups.</summary>
    public sealed class Hud : MonoBehaviour
    {
        RectTransform root;
        Text toast;
        Image toastBg;
        float toastUntil;
        readonly List<(RectTransform rt, Text t, float born)> pops = new List<(RectTransform, Text, float)>();

        public static Hud Create(RectTransform parent)
        {
            var rt = UIKit.Rect(parent, "HUD-FX");
            UIKit.Stretch(rt);
            var h = rt.gameObject.AddComponent<Hud>();
            h.root = rt;
            h.toastBg = UIKit.Panel(rt, new Color(0.14f, 0.15f, 0.18f, 0.88f), "Toast");
            h.toastBg.raycastTarget = false;
            UIKit.Place(h.toastBg.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -260), new Vector2(960, 96));
            h.toast = UIKit.Label(h.toastBg.rectTransform, "", 34, Palette.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(h.toast.rectTransform, 16, 0, 16, 0);
            h.toastBg.gameObject.SetActive(false);
            return h;
        }

        public void Toast(string message, Color? accent = null, float seconds = 2.4f)
        {
            toast.text = message;
            toast.color = accent ?? Palette.Paper;
            toastBg.gameObject.SetActive(true);
            toastUntil = Time.time + seconds;
        }

        public void Award(string text, Color color, float yOffset = 0)
        {
            var t = UIKit.Label(root, text, 58, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.6f); o.effectDistance = new Vector2(3, -3);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 160 + yOffset), new Vector2(1000, 90));
            pops.Add((t.rectTransform, t, Time.time));
        }

        void Update()
        {
            if (toastBg.gameObject.activeSelf && Time.time > toastUntil) toastBg.gameObject.SetActive(false);
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var (rt, t, born) = pops[i];
                float age = Time.time - born;
                if (age > 1.6f) { Destroy(rt.gameObject); pops.RemoveAt(i); continue; }
                rt.anchoredPosition += new Vector2(0, 70 * Time.deltaTime);
                float s = age < 0.12f ? Mathf.Lerp(0.6f, 1.08f, age / 0.12f) : 1;
                rt.localScale = Vector3.one * s;
                var c = t.color; c.a = Mathf.Clamp01((1.6f - age) / 0.5f); t.color = c;
            }
        }
    }

    /// <summary>World-space label (catalogue tags, signage, floating score). Size is in metres.</summary>
    public sealed class WorldText : MonoBehaviour
    {
        public Text Text { get; private set; }
        public Image Background { get; private set; }
        public bool Billboard;
        public bool YawOnly = true;
        float life = -1, born;
        Vector3 rise;

        public static WorldText Create(Transform parent, string text, float heightMetres, Color color, Color? bg = null, float widthMetres = 0)
        {
            var go = new GameObject("WorldText", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            const float ppm = 1000f; // pixels per metre
            float w = widthMetres > 0 ? widthMetres : heightMetres * 8;
            rt.sizeDelta = new Vector2(w * ppm, heightMetres * ppm);
            rt.localScale = Vector3.one / ppm;
            var wt = go.AddComponent<WorldText>();
            if (bg.HasValue)
            {
                wt.Background = UIKit.Panel(rt, bg.Value, "Bg");
                UIKit.Stretch(wt.Background.rectTransform);
            }
            wt.Text = UIKit.Label(rt, text, Mathf.Max(8, Mathf.RoundToInt(heightMetres * ppm * 0.62f)), color, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(wt.Text.rectTransform, heightMetres * ppm * 0.15f, 0, heightMetres * ppm * 0.15f, 0);
            wt.Text.resizeTextForBestFit = true;
            wt.Text.resizeTextMinSize = 4;
            wt.Text.resizeTextMaxSize = wt.Text.fontSize;
            return wt;
        }

        public WorldText Float(float seconds, Vector3 risePerSecond)
        {
            life = seconds; born = Time.time; rise = risePerSecond; Billboard = true;
            return this;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (Billboard && cam != null)
            {
                var d = transform.position - cam.transform.position;
                if (YawOnly) d.y = 0;
                if (d.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            if (life > 0)
            {
                float age = Time.time - born;
                transform.position += rise * Time.deltaTime;
                var c = Text.color; c.a = Mathf.Clamp01((life - age) / 0.4f); Text.color = c;
                if (age > life) Destroy(gameObject);
            }
        }
    }
}
