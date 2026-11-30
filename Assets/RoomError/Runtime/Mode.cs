using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace RoomError
{
    /// <summary>Base for the three game modes. Destroying the mode destroys its scene content, UI and anchors.</summary>
    public abstract class Mode : MonoBehaviour
    {
        protected Game G => Game.I;
        protected ARServices AR => Game.I.AR;
        protected RectTransform Ui;
        protected Transform World;
        readonly List<Transform> anchors = new List<Transform>();

        /// <summary>Does this mode want environment-depth occlusion (when the device supports it and the player allows it)?</summary>
        protected virtual bool WantsOcclusion => true;

        public void Begin(RectTransform ui)
        {
            Ui = ui;
            World = new GameObject("World").transform;
            World.SetParent(transform, false);
            OnBegin();
        }

        protected abstract void OnBegin();

        public void ApplyOcclusion() => AR.SetOcclusion(WantsOcclusion && G.OcclusionAllowed);

        protected Transform Anchor(Pose pose)
        {
            var a = AR.CreateAnchor(pose);
            anchors.Add(a);
            return a;
        }

        protected void ReleaseAnchor(Transform a)
        {
            if (a == null) return;
            anchors.Remove(a);
            Destroy(a.gameObject);
        }

        protected virtual void OnDestroy()
        {
            ARServices.SetGridFocus(Vector3.zero, 0);
            foreach (var a in anchors) if (a != null) Destroy(a.gameObject);
            anchors.Clear();
        }

        protected void Quit() => G.ShowTitle();

        // ------------------------------------------------------------------ shared UI pieces

        protected RectTransform TopBar(string modeCode, string title, Color accent)
        {
            var bar = UIKit.Panel(Ui, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.92f), "TopBar");
            UIKit.Strip(bar.rectTransform, true, 130, 0);
            var stripe = UIKit.Panel(bar.rectTransform, accent, "Stripe");
            UIKit.Strip(stripe.rectTransform, false, 6, 0);
            var code = UIKit.Label(bar.rectTransform, modeCode, 22, Palette.InkSoft, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(code.rectTransform, new Vector2(0, 1), new Vector2(150, -14), new Vector2(500, 34), new Vector2(0, 1));
            var t = UIKit.Label(bar.rectTransform, title, 44, Palette.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0, 1), new Vector2(150, -46), new Vector2(560, 70), new Vector2(0, 1));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 22; t.resizeTextMaxSize = 44;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var back = UIKit.Button(bar.rectTransform, "←", Quit, ButtonStyle.Secondary, 50);
            UIKit.Place((RectTransform)back.transform, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(104, 96), new Vector2(0, 0.5f));
            return bar.rectTransform;
        }

        /// <summary>Instruction card shown while the player scans the room. Calls onReady when the player continues.</summary>
        protected IEnumerator Scan(string heading, string instructions, Func<float> progress, string readyLabel, Action onReady, Func<string> status = null)
        {
            var panel = UIKit.Panel(Ui, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, 0.94f), "ScanPanel");
            UIKit.Place(panel.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1000, 470), new Vector2(0.5f, 0));
            var h = UIKit.Label(panel.rectTransform, heading, 44, Palette.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(h.rectTransform, new Vector2(0, 1), new Vector2(40, -30), new Vector2(920, 60), new Vector2(0, 1));
            var body = UIKit.Label(panel.rectTransform, instructions, 30, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(body.rectTransform, new Vector2(0, 1), new Vector2(40, -100), new Vector2(920, 130), new Vector2(0, 1));
            var track = UIKit.Panel(panel.rectTransform, Palette.PaperDark, "Track");
            UIKit.Place(track.rectTransform, new Vector2(0, 1), new Vector2(40, -250), new Vector2(920, 26), new Vector2(0, 1));
            var fill = UIKit.Panel(track.rectTransform, Palette.Corporate, "Fill");
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var stat = UIKit.Label(panel.rectTransform, "", 26, Palette.InkSoft, TextAnchor.UpperLeft);
            UIKit.Place(stat.rectTransform, new Vector2(0, 1), new Vector2(40, -290), new Vector2(920, 40), new Vector2(0, 1));
            bool go = false;
            var btn = UIKit.Button(panel.rectTransform, readyLabel, () => go = true, ButtonStyle.Primary, 38);
            UIKit.Place((RectTransform)btn.transform, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(920, 110), new Vector2(0.5f, 0));
            btn.interactable = false;
            float pingTimer = 0;
            bool wasReady = false;
            while (!go)
            {
                float p = Mathf.Clamp01(progress());
                fill.rectTransform.anchorMax = new Vector2(p, 1);
                fill.color = p >= 1 ? Palette.Valid : Palette.Corporate;
                stat.text = status != null ? status() : $"SURVEY {p * 100:0}%";
                bool ready = p >= 1 && G.Tracking;
                btn.interactable = ready;
                if (ready && !wasReady) Sfx.Play(SfxId.Ping, 0.6f);
                wasReady = ready;
                pingTimer += Time.deltaTime;
                if (!ready && pingTimer > 2.2f) { pingTimer = 0; Sfx.Play(SfxId.Tick, 0.25f, 0.7f); }
                yield return null;
            }
            Destroy(panel.gameObject);
            onReady();
        }

        protected Image Card(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, float alpha = 0.92f)
        {
            var c = UIKit.Panel(parent, new Color(Palette.Paper.r, Palette.Paper.g, Palette.Paper.b, alpha), "Card");
            UIKit.Place(c.rectTransform, anchor, pos, size);
            return c;
        }

        protected Button Btn(RectTransform parent, string text, Action click, Vector2 anchor, Vector2 pos, Vector2 size, ButtonStyle style = ButtonStyle.Secondary, int font = 32)
        {
            var b = UIKit.Button(parent, text, click, style, font);
            UIKit.Place((RectTransform)b.transform, anchor, pos, size);
            return b;
        }

        /// <summary>Modal results panel (corporate report style). Rows are label/value pairs.</summary>
        protected RectTransform Report(string heading, string subheading, IList<(string, string)> rows, string rating, params (string label, Action action, ButtonStyle style)[] buttons)
        {
            var dim = UIKit.Panel(Ui, new Color(0, 0, 0, 0.35f), "Dim");
            UIKit.Stretch(dim.rectTransform, -200, -200, -200, -200);
            var p = UIKit.Panel(dim.rectTransform, Palette.Paper, "Report");
            float h = 520 + rows.Count * 74 + buttons.Length * 0;
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, h));
            var bar = UIKit.Panel(p.rectTransform, Palette.Corporate, "Bar");
            UIKit.Strip(bar.rectTransform, true, 12, 0);
            var t = UIKit.Label(p.rectTransform, heading, 64, Palette.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(900, 80), new Vector2(0.5f, 1));
            var st = UIKit.Label(p.rectTransform, subheading, 26, Palette.InkSoft, TextAnchor.UpperCenter);
            UIKit.Place(st.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -125), new Vector2(900, 40), new Vector2(0.5f, 1));
            for (int i = 0; i < rows.Count; i++)
            {
                float y = -190 - i * 74;
                var l = UIKit.Label(p.rectTransform, rows[i].Item1, 34, Palette.InkSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.Place(l.rectTransform, new Vector2(0, 1), new Vector2(60, y), new Vector2(520, 60), new Vector2(0, 1));
                var v = UIKit.Label(p.rectTransform, rows[i].Item2, 40, Palette.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
                UIKit.Place(v.rectTransform, new Vector2(1, 1), new Vector2(-60, y), new Vector2(420, 60), new Vector2(1, 1));
                var rule = UIKit.Rule(p.rectTransform, Palette.PaperDark, 2);
                UIKit.Place(rule.rectTransform, new Vector2(0.5f, 1), new Vector2(0, y - 66), new Vector2(840, 2), new Vector2(0.5f, 1));
            }
            var r = UIKit.Label(p.rectTransform, rating, 40, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(r.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(900, 110), new Vector2(0.5f, 0));
            float bw = (900 - (buttons.Length - 1) * 20f) / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                var (label, action, style) = buttons[i];
                var b = UIKit.Button(p.rectTransform, label, () => { Destroy(dim.gameObject); action(); }, style, 34);
                UIKit.Place((RectTransform)b.transform, new Vector2(0, 0), new Vector2(30 + i * (bw + 20), 40), new Vector2(bw, 110), Vector2.zero);
            }
            return dim.rectTransform;
        }
    }
}
