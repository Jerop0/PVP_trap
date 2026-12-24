using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RuneTrap
{
    // The design system: colours, fonts, panels, buttons, bars. Every screen is built only from these pieces.
    // All sizes are in units of a 720-high landscape screen.
    public class Ui
    {
        public static readonly Color Back = Look.Rgb(0x101827), Panel = Look.Rgb(0x172338), Raised = Look.Rgb(0x24354D), Gold = Look.Rgb(0xF5C66A), Text = Look.Rgb(0xF4F1E8), Dim = Look.Rgb(0xB5C2D4),
            Good = Look.Rgb(0x49C891), Bad = Look.Rgb(0xEF625F), Mana = Look.Rgb(0x559CFA), Ink = Look.Rgb(0x241703);

        public readonly Canvas Canvas;
        public readonly RectTransform Safe;         // inside notches and round corners
        public readonly RectTransform Full;         // the whole screen, for backgrounds
        public Action Click = delegate { };
        static Font heading, body, bold;
        Rect lastSafe;
        Vector2Int lastSize;
        readonly CanvasScaler scaler;

        public Ui()
        {
            heading = heading ?? Load("Heading");
            body = body ?? Load("Body");
            bold = bold ?? Load("BodyBold");
            var g = new GameObject("Interface", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            UnityEngine.Object.DontDestroyOnLoad(g);
            Canvas = g.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = g.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;      // 4:3 tablets get smaller parts instead of cut ones
            if (EventSystem.current == null && UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
                UnityEngine.Object.DontDestroyOnLoad(new GameObject("Events", typeof(EventSystem), typeof(StandaloneInputModule)));
            Full = Rect("Full", Canvas.transform);
            Safe = Rect("Safe", Canvas.transform);
            Fit();
        }

        static Font Load(string name)
        {
            Font f = Resources.Load<Font>("Fonts/" + name);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // Call every frame: follows rotation, split screen and cutouts.
        public void Fit()
        {
            var size = new Vector2Int(View.Width, View.Height);
            if (View.Safe == lastSafe && size == lastSize) return;
            lastSafe = View.Safe;
            lastSize = size;
            Safe.anchorMin = new Vector2(lastSafe.xMin / size.x, lastSafe.yMin / size.y);
            Safe.anchorMax = new Vector2(lastSafe.xMax / size.x, lastSafe.yMax / size.y);
            Safe.offsetMin = Safe.offsetMax = Vector2.zero;
        }

        public float Width { get { return ((RectTransform)Canvas.transform).rect.width; } }

        // ---------------- placing ----------------

        public static RectTransform Rect(string name, Transform parent)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        // ax, ay: which point of the parent (0..1, y up). The same point of the object is placed there, moved by x, y (y down).
        public static T At<T>(T c, float ax, float ay, float x, float y, float w, float h) where T : Component
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return c;
        }

        // From the top left corner of the parent.
        public static T Put<T>(T c, float x, float y, float w, float h) where T : Component { return At(c, 0, 1, x, y, w, h); }
        // Fills the parent, with these gaps.
        public static T Fill<T>(T c, float left = 0, float top = 0, float right = 0, float bottom = 0) where T : Component
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
            return c;
        }

        public static void Empty(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { GameObject g = t.GetChild(i).gameObject; g.SetActive(false); UnityEngine.Object.Destroy(g); } }

        // ---------------- pieces ----------------

        public static Image Image(Transform parent, Sprite s, Color c, bool touch = false)
        {
            Image i = Rect("Image", parent).gameObject.AddComponent<Image>();
            i.sprite = s;
            i.color = c;
            i.raycastTarget = touch;
            if (s != null && s.border.sqrMagnitude > 0) i.type = UnityEngine.UI.Image.Type.Sliced;
            return i;
        }

        public static Image Icon(Transform parent, string name, Color c) { Image i = Image(parent, Art.Icon(name), c); i.preserveAspect = true; return i; }

        // A panel with a thin border. touch = true keeps taps from reaching what lies behind.
        public static RectTransform Box(Transform parent, Color fill, Color border, bool touch = true)
        {
            Image i = Image(parent, Art.PanelSprite, fill, touch);
            i.name = "Panel";
            if (border.a > 0) { Image f = Image(i.transform, Art.FrameSprite, border); f.name = "Border"; }
            return (RectTransform)i.transform;
        }
        public static RectTransform Card(Transform parent) { return Box(parent, new Color(Panel.r, Panel.g, Panel.b, 0.94f), new Color(Gold.r, Gold.g, Gold.b, 0.4f)); }
        public static RectTransform Inner(Transform parent) { return Box(parent, Raised, Color.clear, false); }

        public static Text Label(Transform parent, string s, int size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft, bool strong = false)
        {
            UnityEngine.UI.Text t = Rect("Text", parent).gameObject.AddComponent<UnityEngine.UI.Text>();
            t.font = strong ? bold : body;
            t.fontSize = size;
            t.color = c;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.supportRichText = false;          // player names stay plain text
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 0.95f;
            t.text = Words.T(s);
            return t;
        }

        public static Text Title(Transform parent, string s, int size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            UnityEngine.UI.Text t = Label(parent, s, size, c, anchor);
            t.font = heading;
            Shade(t, 0.6f);
            return t;
        }

        public static void Shade(Graphic g, float a)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, a);
            s.effectDistance = new Vector2(1.5f, -2);
        }

        public enum Style { Primary, Normal, Quiet, Danger }

        public Button Button(Transform parent, string s, Style style, Action run, string icon = null, int size = 22)
        {
            Color back = style == Style.Primary ? Gold : style == Style.Danger ? Bad : style == Style.Normal ? new Color(0.24f, 0.36f, 0.54f) : new Color(0.15f, 0.22f, 0.33f, 0.92f);
            Color front = style == Style.Primary ? Ink : Text;
            Image i = Image(parent, Art.ButtonSprite, back, true);
            i.name = "Button " + s;
            Button b = Press(i, run);
            float pad = 14;
            if (icon != null)
            {
                Image m = Icon(i.transform, icon, front);
                if (string.IsNullOrEmpty(s)) Fill(m, 12, 12, 12, 12);
                else { At(m, 0, 0.5f, 14, 0, size + 8, size + 8); pad = size + 28; }
            }
            if (!string.IsNullOrEmpty(s)) { UnityEngine.UI.Text t = Label(i.transform, s, size, front, TextAnchor.MiddleCenter, true); t.name = "Label"; Fill(t, pad, 2, icon != null ? 14 : pad, 4); t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = Mathf.Min(size, 16); }
            return b;
        }

        // Makes any picture a button that sinks a little when pressed.
        public Button Press(Image i, Action run)
        {
            Button b = i.gameObject.AddComponent<Button>();
            i.raycastTarget = true;
            b.targetGraphic = i;
            ColorBlock c = b.colors;
            c.highlightedColor = Color.white; c.selectedColor = Color.white; c.pressedColor = new Color(0.78f, 0.78f, 0.78f); c.disabledColor = new Color(0.5f, 0.5f, 0.55f, 0.6f); c.fadeDuration = 0.06f;
            b.colors = c;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            i.gameObject.AddComponent<Sink>();
            b.onClick.AddListener(() => { Click(); run(); });
            return b;
        }

        public static void Enable(Button b, bool on)
        {
            b.interactable = on;
            foreach (UnityEngine.UI.Text t in b.GetComponentsInChildren<UnityEngine.UI.Text>()) { Color c = t.color; c.a = on ? 1 : 0.55f; t.color = c; }
        }

        public class Meter
        {
            public RectTransform Root; public Image Front, Ghost; public UnityEngine.UI.Text Label;
            float ghost = 1;
            public void Set(float v, bool instant = false)
            {
                v = Mathf.Clamp01(v);
                ghost = instant || v > ghost ? v : Mathf.MoveTowards(ghost, v, UnityEngine.Time.deltaTime * 0.45f);
                Front.rectTransform.anchorMax = new Vector2(v, 1);
                if (Ghost != null) Ghost.rectTransform.anchorMax = new Vector2(ghost, 1);
            }
        }

        // The pale part shows what was just lost.
        public static Meter Bar(Transform parent, Color c, bool withGhost = false, int text = 0)
        {
            var m = new Meter { Root = (RectTransform)Image(parent, Art.BarSprite, new Color(0.03f, 0.05f, 0.09f, 0.85f)).transform };
            RectTransform inner = Fill(Rect("Inner", m.Root), 3, 3, 3, 3);
            if (withGhost) { m.Ghost = Image(inner, null, new Color(1, 0.9f, 0.7f, 0.75f)); Fill(m.Ghost); }
            m.Front = Image(inner, Art.BarSprite, c);
            Fill(m.Front);
            if (text > 0) { m.Label = Label(m.Root, "", text, Text, TextAnchor.MiddleCenter, true); Shade(m.Label, 0.8f); }
            return m;
        }

        // A list that scrolls up and down. Add rows to the returned transform with Row().
        public static RectTransform Scroll(Transform parent, out ScrollRect scroll)
        {
            Image area = Image(parent, null, new Color(0, 0, 0, 0.001f), true);
            area.name = "Scroll";
            area.gameObject.AddComponent<RectMask2D>();
            scroll = area.gameObject.AddComponent<ScrollRect>();
            RectTransform content = Rect("Content", area.transform);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30;
            scroll.decelerationRate = 0.1f;
            return content;
        }

        // Tabs in a row. Returns nothing; pick() rebuilds the screen.
        public void Tabs(Transform parent, string[] names, int chosen, Action<int> pick, float width, float height = 48)
        {
            float w = (width - 6 * (names.Length - 1)) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                Button b = Button(parent, names[i], i == chosen ? Style.Primary : Style.Quiet, () => pick(n), null, 19);
                Put(b, i * (w + 6), 0, w, height);
            }
        }

        public InputField Field(Transform parent, string hint, bool password = false, int max = 24)
        {
            RectTransform box = Box(parent, new Color(0.05f, 0.08f, 0.14f), new Color(Dim.r, Dim.g, Dim.b, 0.5f));
            InputField f = box.gameObject.AddComponent<InputField>();
            UnityEngine.UI.Text t = Label(box, "", 22, Text), h = Label(box, hint, 20, new Color(Dim.r, Dim.g, Dim.b, 0.6f));
            Fill(t, 16, 4, 16, 4); Fill(h, 16, 4, 16, 4);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            f.textComponent = t;
            f.placeholder = h;
            f.characterLimit = max;
            if (password) f.contentType = InputField.ContentType.Password;
            return f;
        }

        public void Slider(Transform parent, float value, float min, float max, Action<float> set)
        {
            Image back = Image(parent, Art.BarSprite, new Color(0.03f, 0.05f, 0.09f, 0.9f), true);
            At(back, 0.5f, 0.5f, 0, 0, 0, 16);
            back.rectTransform.anchorMin = new Vector2(0, 0.5f); back.rectTransform.anchorMax = new Vector2(1, 0.5f); back.rectTransform.sizeDelta = new Vector2(0, 16);
            Slider s = parent.gameObject.AddComponent<Slider>();
            RectTransform fillArea = Fill(Rect("Fill", back.transform), 3, 3, 3, 3), handleArea = Fill(Rect("Handle", back.transform), 12, 0, 12, 0);
            Image fill = Image(fillArea, Art.BarSprite, Gold), knob = Image(handleArea, Art.Disc, Text, true);
            Fill(fill);
            knob.rectTransform.sizeDelta = new Vector2(34, 18);
            s.fillRect = fill.rectTransform; s.handleRect = knob.rectTransform; s.targetGraphic = knob;
            s.minValue = min; s.maxValue = max; s.value = value;
            s.onValueChanged.AddListener(v => set(v));
        }

        // A round spell picture.
        public static RectTransform Spell(Transform parent, string icon, Color c, bool on = true)
        {
            RectTransform r = Rect("Spell", parent);
            Image(r, Art.Disc, on ? new Color(c.r * 0.32f, c.g * 0.32f, c.b * 0.36f, 1) : new Color(0.12f, 0.14f, 0.19f));
            Fill(Icon(r, icon, on ? Color.Lerp(c, Color.white, 0.35f) : new Color(0.45f, 0.48f, 0.55f)), 14, 14, 14, 14);
            Image(r, Art.Hoop, on ? c : new Color(0.3f, 0.33f, 0.4f));
            return r;
        }

        public static void Stars(Transform parent, int bits, float size)
        {
            for (int i = 0; i < 3; i++) At(Icon(parent, "star", (bits & (1 << i)) != 0 ? Gold : new Color(0.25f, 0.32f, 0.43f)), 0, 0.5f, i * (size + 3), 0, size, size);
        }

        public static string Time(float s) { return (int)s / 60 + ":" + ((int)s % 60).ToString("00"); }
        public static string Left(TimeSpan t) { return t.TotalDays >= 1 ? (int)t.TotalDays + "d " + t.Hours + "h" : t.TotalHours >= 1 ? (int)t.TotalHours + "h " + t.Minutes + "m" : Math.Max(0, t.Minutes) + "m"; }
    }

    // The size of the picture. Automatic screenshots draw into a texture and set their own size.
    public static class View
    {
        public static Vector2Int Fixed;
        public static int Width { get { return Fixed.x > 0 ? Fixed.x : Screen.width; } }
        public static int Height { get { return Fixed.x > 0 ? Fixed.y : Screen.height; } }
        public static Rect Safe { get { return Fixed.x > 0 ? new Rect(0, 0, Fixed.x, Fixed.y) : Screen.safeArea; } }
    }

    // Small press animation.
    public class Sink : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        float now = 1, goal = 1;
        public void OnPointerDown(PointerEventData e) { goal = 0.95f; }
        public void OnPointerUp(PointerEventData e) { goal = 1; }
        void OnDisable() { now = goal = 1; transform.localScale = Vector3.one; }
        void Update()
        {
            if (now == goal) return;
            now = Mathf.MoveTowards(now, goal, UnityEngine.Time.unscaledDeltaTime * 0.8f);
            transform.localScale = Vector3.one * now;
        }
    }

    // Fades and slides a page in.
    public class Entrance : MonoBehaviour
    {
        CanvasGroup group;
        float t;
        public static void On(RectTransform r)
        {
            if (Application.isBatchMode) return;
            r.gameObject.AddComponent<Entrance>();
        }
        void Awake() { group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0; }
        void Update()
        {
            t += UnityEngine.Time.unscaledDeltaTime * (Settings.Calm ? 100 : 6);
            group.alpha = Mathf.Clamp01(t);
            float k = 1 - Mathf.Clamp01(t);
            transform.localPosition = new Vector3(0, -14 * k * k, 0);
            if (t >= 1) { transform.localPosition = Vector3.zero; Destroy(this); }
        }
    }
}
