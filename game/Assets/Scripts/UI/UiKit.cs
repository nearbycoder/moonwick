using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MW
{
    /// Pictures the UI draws for itself at boot: gradients, the flame of the logo, the moon, the PlayStation shapes, and
    /// the ember icon rendered from its model. All white, tinted by the Image that shows them.
    public static class Art
    {
        static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();

        delegate float Shape(Vector2 p, float aa);   // p in 0..1, returns alpha
        static Sprite Draw(string key, int w, int h, Shape f, Vector4 border = default)
        {
            if (made.TryGetValue(key, out var s) && s) return s;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = key };
            var px = new Color32[w * h]; float aa = 1.3f / Mathf.Max(w, h);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(f(new Vector2((x + .5f) / w, (y + .5f) / h), aa)) * 255));
            tex.SetPixels32(px); tex.Apply();
            return made[key] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);
        }
        static float Fill(float d, float aa) => Mathf.Clamp01(.5f - d / aa);
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        /// Left to right: opaque to clear, easing out (for panels behind menus).
        public static Sprite FadeRight => Draw("fade-right", 256, 4, (p, aa) => 1 - Smooth(Mathf.InverseLerp(.35f, 1, p.x)) * .999f);
        /// The same, solid for longer: the title's panel, so the whole menu sits on dark whatever sweeps past behind it.
        public static Sprite FadeRightLong => Draw("fade-right-long", 256, 4, (p, aa) => 1 - Smooth(Mathf.InverseLerp(.47f, 1, p.x)) * .999f);
        /// Clear at both ends, full in the middle third (for thin rules and underlines).
        public static Sprite Rule => Draw("rule", 256, 4, (p, aa) => Smooth(p.x / .35f) * Smooth((1 - p.x) / .35f));
        /// Full on the left, gone by the right end (an underline that burns out).
        public static Sprite Burn => Draw("burn", 256, 4, (p, aa) => Smooth(p.x / .06f) * (1 - Smooth(Mathf.InverseLerp(.25f, 1, p.x))));
        /// A soft-edged box, 9-sliced: full in the middle, feathering out over its 64 px border (text underlays).
        public static Sprite SoftBox => Draw("soft-box", 130, 130, (p, aa) =>
        {
            float dx = Mathf.Max(0, Mathf.Abs(p.x - .5f) * 130 - 1), dy = Mathf.Max(0, Mathf.Abs(p.y - .5f) * 130 - 1);
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 64f; return Smooth(1 - d);
        }, new Vector4(64, 64, 64, 64));
        /// Bottom to top: opaque to clear.
        public static Sprite FadeUp => Draw("fade-up", 4, 256, (p, aa) => 1 - Smooth(p.y));

        /// The logo's flame: a teardrop with a bright core cut in. Alpha .55 for the outer body, 1 for the core.
        public static Sprite Flame => Draw("flame", 96, 128, (p, aa) =>
        {
            float Tear(Vector2 q, Vector2 c, float r, float h)
            {
                Vector2 f = q - c; if (f.y < 0) return f.magnitude - r;
                float up = Mathf.Clamp01(f.y / h); float w = r * Mathf.Pow(1 - up, 1.35f) * (1 + up * .35f);
                return Mathf.Max(Mathf.Abs(f.x + Mathf.Sin(up * 2.6f) * r * .18f * up) - w, f.y - h);
            }
            var q2 = new Vector2(p.x, p.y * 128f / 96f);
            float outer = Tear(q2, new Vector2(.5f, .42f), .3f, .82f), core = Tear(q2, new Vector2(.5f, .38f), .15f, .4f);
            return Mathf.Max(Fill(outer, aa) * .62f, Fill(core, aa));
        });

        /// The moon on the altitude rail: a disc with two soft maria.
        public static Sprite Moon => Draw("moon", 64, 64, (p, aa) =>
        {
            float d = (p - new Vector2(.5f, .5f)).magnitude - .46f;
            float m = 1 - .22f * Smooth(1 - (p - new Vector2(.38f, .58f)).magnitude / .14f) - .16f * Smooth(1 - (p - new Vector2(.62f, .36f)).magnitude / .1f);
            return Fill(d, aa) * m;
        });

        /// PlayStation's cross and circle, and a ring to sit them (and Xbox letters) in.
        public static Sprite Cross => Draw("cross", 64, 64, (p, aa) =>
        {
            Vector2 c = p - new Vector2(.5f, .5f);
            float a = Mathf.Abs(c.x - c.y) / 1.414f, b = Mathf.Abs(c.x + c.y) / 1.414f, l = Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.y));
            return Fill(Mathf.Max(Mathf.Min(a, b) - .055f, l - .3f), aa);
        });
        public static Sprite Circle => Draw("circle", 64, 64, (p, aa) => Fill(Mathf.Abs((p - new Vector2(.5f, .5f)).magnitude - .24f) - .05f, aa));
        public static Sprite Ring => Draw("ring", 64, 64, (p, aa) => Fill(Mathf.Abs((p - new Vector2(.5f, .5f)).magnitude - .455f) - .03f, aa) + Fill((p - new Vector2(.5f, .5f)).magnitude - .43f, aa) * .16f);
        /// A key cap: rounded outline with a faint fill, nine-sliced.
        public static Sprite Key => Draw("key", 64, 64, (p, aa) =>
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - .5f), Mathf.Abs(p.y - .5f)) - new Vector2(.47f - .2f, .47f - .2f);
            float d = new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - .2f;
            return Fill(Mathf.Abs(d + .02f) - .02f, aa) + Fill(d, aa) * .16f;
        }, new Vector4(22, 22, 22, 22));

        /// Outline plus a soft dark underlay, so cream text reads over bright sky and white junk alike.
        public static Underlay Lift(Text t, float under = .4f, float outline = .5f)
        {
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, outline); o.effectDistance = new Vector2(1.4f, -1.4f);
            if (under <= 0) return null;
            // a sibling just before the text, so it draws underneath (a Text's children draw over it)
            var u = new GameObject(t.name + " underlay", typeof(RectTransform)).AddComponent<Image>(); u.raycastTarget = false;
            u.sprite = SoftBox; u.type = Image.Type.Sliced; u.color = new Color(.01f, .015f, .03f, under);
            u.rectTransform.SetParent(t.transform.parent, false); u.transform.SetSiblingIndex(t.transform.GetSiblingIndex());
            u.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var ul = u.gameObject.AddComponent<Underlay>(); ul.text = t; return ul;
        }

        // ---------------------------------------------------------------- the ember, from its model
        static Sprite ember;
        /// Renders shared/ember.fbx once into a 128 px sprite (lit, on a clear background). Falls back to a dot.
        public static Sprite Ember(Sprite fallback, bool again = false)
        {
            if (ember && !again) return ember;
            var prefab = Resources.Load<GameObject>("Models/shared/ember");
            if (!prefab) return fallback;
            const int n = 128; const int layer = 31;
            // far above the spire: the height fog (MWLighting) fills everything below the sea, and would paint it flat
            var root = new GameObject("Ember icon"); root.transform.position = new Vector3(0, 9000, 0);
            var g = Object.Instantiate(prefab, root.transform, false); g.transform.localRotation = Quaternion.Euler(-18, 28, 8);
            var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { Object.Destroy(root); return fallback; }
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            g.SetLayerRecursive(layer);
            var cg = new GameObject("Ember camera"); cg.transform.SetParent(root.transform, false);
            var cam = cg.AddComponent<Camera>(); cam.enabled = false; cam.cullingMask = 1 << layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.orthographic = true; float ext = Mathf.Max(b.extents.x, b.extents.y, b.extents.z); cam.orthographicSize = ext * 1.08f;
            cam.transform.position = b.center - Vector3.forward * (ext * 4 + 1); cam.transform.LookAt(b.center); cam.nearClipPlane = .01f; cam.farClipPlane = ext * 8 + 2;
            var data = cg.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.renderShadows = false;
            var lg = new GameObject("Ember light"); lg.transform.SetParent(root.transform, false); lg.transform.rotation = Quaternion.Euler(35, -40, 0);
            var light = lg.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.6f; light.color = new Color(1, .93f, .82f); light.cullingMask = 1 << layer;
            var fill = new GameObject("Ember fill").AddComponent<Light>(); fill.transform.SetParent(root.transform, false); fill.transform.rotation = Quaternion.Euler(-20, 150, 0);
            fill.type = LightType.Directional; fill.intensity = .5f; fill.color = new Color(.75f, .8f, 1f); fill.cullingMask = 1 << layer;
            var rt = new RenderTexture(n, n, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            // URP lights with the sun (RenderSettings.sun, or the brightest directional): make the icon's key light the
            // sun for this one render, with the world's sun off, or the model comes out as a silhouette
            var sun = RenderSettings.sun; bool sunOn = sun && sun.enabled; if (sun) sun.enabled = false; RenderSettings.sun = light;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            RenderSettings.sun = sun; if (sun) sun.enabled = sunOn;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ember icon" };
            tex.ReadPixels(new Rect(0, 0, n, n), 0, 0); tex.Apply(); RenderTexture.active = prev;
            rt.Release(); Object.Destroy(rt); Object.Destroy(root);
            // a model with no alpha in its shader writes 1 everywhere it drew; the clear stays 0
            int seen = 0; var px = tex.GetPixels32(); foreach (var c in px) if (c.a > 8) seen++;
            if (seen < n * n / 50) { Object.Destroy(tex); return fallback; }
            return ember = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }
    }

    /// Keeps a soft dark blob the size of its text's glyphs, behind it, following the text as it moves.
    public class Underlay : MonoBehaviour
    {
        public Text text; public Vector2 pad = new Vector2(46, 22);
        RectTransform rt; Image img; string last; int lastSize; Vector2 lastBox; Vector3 lastPos;
        void LateUpdate()
        {
            if (!text) { Destroy(gameObject); return; }
            img ??= GetComponent<Image>(); rt ??= (RectTransform)transform;
            bool on = text.isActiveAndEnabled && !string.IsNullOrEmpty(text.text);
            if (img.enabled != on) img.enabled = on;
            if (!on) return;
            var tr = text.rectTransform; var box = tr.rect;
            if (text.text == last && text.fontSize == lastSize && box.size == lastBox && tr.position == lastPos) return;
            last = text.text; lastSize = text.fontSize; lastBox = box.size; lastPos = tr.position;
            float w = Mathf.Min(text.preferredWidth, box.width), h = Mathf.Min(text.preferredHeight, Mathf.Max(box.height, text.fontSize * 1.2f));
            int a = (int)text.alignment; float ax = a % 3 * .5f, ay = 1 - a / 3 * .5f;
            var centre = new Vector2(Mathf.Lerp(box.xMin + w / 2, box.xMax - w / 2, ax), Mathf.Lerp(box.yMin + h / 2, box.yMax - h / 2, ay));
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(w + pad.x * 2, h + pad.y * 2);
            img.pixelsPerUnitMultiplier = 64f / Mathf.Max(4, Mathf.Min(pad.x, pad.y));   // the feather is as wide as the smaller pad
            rt.position = tr.TransformPoint(centre);
        }
    }

    /// A line of text with button glyphs in it: "Press [✕] again", "[k:Space] to jump", "[lantern] to jump". Tokens in
    /// square brackets become key caps (k: for keyboard keys), round badges (pad letters and PlayStation shapes) or the
    /// lantern. Laid out left to right and centred on the line's anchor.
    public class GlyphLine : MonoBehaviour
    {
        public Font font; public int size = 28; public Color colour = Color.white; public float lift = .4f;
        public string Text { get; private set; } = "";
        readonly List<GameObject> parts = new List<GameObject>();
        HorizontalLayoutGroup row;

        public static GlyphLine Make(Transform parent, Font font, int size, Color colour, float lift = .4f)
        {
            var g = new GameObject("Glyph line", typeof(RectTransform)); g.transform.SetParent(parent, false);
            var l = g.AddComponent<GlyphLine>(); l.font = font; l.size = size; l.colour = colour; l.lift = lift;
            l.row = g.AddComponent<HorizontalLayoutGroup>(); l.row.childAlignment = TextAnchor.MiddleCenter; l.row.spacing = size * .28f;
            l.row.childControlWidth = l.row.childControlHeight = true; l.row.childForceExpandWidth = l.row.childForceExpandHeight = false;
            var fit = g.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return l;
        }

        public void Set(string s)
        {
            s ??= ""; if (s == Text) return; Text = s;
            foreach (var p in parts) Destroy(p); parts.Clear();
            int at = 0;
            while (at < s.Length)
            {
                int open = s.IndexOf('[', at);
                int close = open < 0 ? -1 : s.IndexOf(']', open);
                if (open < 0 || close < 0) { Words(s.Substring(at)); break; }
                if (open > at) Words(s.Substring(at, open - at));
                Glyph(s.Substring(open + 1, close - open - 1));
                at = close + 1;
            }
        }

        void Words(string w)
        {
            w = w.Trim(); if (w.Length == 0) return;
            var g = new GameObject("Words", typeof(RectTransform)); g.transform.SetParent(transform, false);
            var t = g.AddComponent<UnityEngine.UI.Text>(); t.font = font; t.fontSize = size; t.color = colour; t.text = w; t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.alignment = TextAnchor.MiddleCenter;
            g.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .5f);
            parts.Add(g);
        }

        void Glyph(string token)
        {
            bool key = token.StartsWith("k:"); string label = key ? token.Substring(2) : token;
            float h = size * 1.32f;
            var g = new GameObject("Glyph " + label, typeof(RectTransform)); g.transform.SetParent(transform, false); parts.Add(g);
            var le = g.AddComponent<LayoutElement>(); le.preferredHeight = h;
            var bg = g.AddComponent<Image>(); bg.raycastTarget = false; bg.color = colour;
            Image Icon(Sprite sp, float k) { var i = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>(); i.transform.SetParent(g.transform, false); i.sprite = sp; i.color = colour; i.raycastTarget = false; i.preserveAspect = true; var r = i.rectTransform; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = Vector2.one * h * k; return i; }
            UnityEngine.UI.Text Letter(string s, int px) { var t = new GameObject("Letter", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>(); t.transform.SetParent(g.transform, false); t.font = font; t.fontSize = px; t.color = colour; t.text = s; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return t; }
            if (token == "lantern") { bg.sprite = Ui.Lantern(); bg.preserveAspect = true; le.preferredWidth = h * 1.05f; le.preferredHeight = h * 1.15f; return; }
            if (token == "✕" || token == "○")
            {
                bg.sprite = Art.Ring; le.preferredWidth = h;
                Icon(token == "✕" ? Art.Cross : Art.Circle, .78f).color = token == "✕" ? new Color(.62f, .76f, 1f) : new Color(1f, .55f, .55f);
                return;
            }
            if (!key && label.Length == 1)
            {
                bg.sprite = Art.Ring; le.preferredWidth = h;
                var t = Letter(label, Mathf.RoundToInt(size * .78f)); t.fontStyle = FontStyle.Bold; return;
            }
            // a key cap or a shoulder button: rounded box around its name
            bg.sprite = Art.Key; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 64f / h;
            var l = Letter(label, Mathf.RoundToInt(size * (key ? .72f : .7f)));
            le.preferredWidth = Mathf.Max(h, l.preferredWidth + size * .9f);
        }
    }

    /// Menu items: no pill behind the selected one. The label brightens and steps right, and Ui moves an ember bullet to
    /// it. Rows (settings) keep a faint band so the name and the value read as one line. Hovering selects.
    public class Pick : MonoBehaviour, IPointerEnterHandler
    {
        public Text label; public Image band; public bool row; float t; float x0 = -1;
        public static readonly Color Rest = new Color(.96f, .92f, .82f, .8f);
        public void OnPointerEnter(PointerEventData e) { if (EventSystem.current && GetComponent<Selectable>().interactable) EventSystem.current.SetSelectedGameObject(gameObject); }
        public bool On => EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
        void OnEnable() { t = On ? 1 : 0; Apply(); }
        void Update() { float want = On ? 1 : 0; if (t == want) return; t = Mathf.MoveTowards(t, want, Time.unscaledDeltaTime * 7); Apply(); }
        void Apply()
        {
            if (!label) return;
            if (x0 < 0) x0 = label.rectTransform.offsetMin.x;
            float e = t * t * (3 - 2 * t);
            label.color = Color.Lerp(Rest, Ui.Cream, e);
            label.rectTransform.offsetMin = new Vector2(x0 + 12 * e, label.rectTransform.offsetMin.y);
            if (band) band.color = new Color(1, .78f, .5f, row ? .045f + .07f * e : 0);
        }
        /// Straight to the selected or resting look (for screenshots).
        public void Snap() { t = On ? 1 : 0; Apply(); }
    }
}
