using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MoneyRank.V4.Presentation
{
    public enum UiAnchor { TL, TR, BL, BR, TC, BC, C, Stretch }

    /// <summary>Tiny code-built uGUI toolkit (flat design, brand palette). Reference resolution 1920x1080.</summary>
    public static class V4Ui
    {
        public static readonly Color Ink = Rgb(8, 8, 9);
        public static readonly Color Panel = Rgb(18, 17, 15);
        public static readonly Color PanelLight = Rgb(43, 37, 26);   // secondary button surface
        public static readonly Color Raised = Rgb(34, 30, 21);
        public static readonly Color Gold = Rgb(232, 186, 61);
        public static readonly Color Teal = Rgb(117, 87, 23);        // deep gold (brand), name kept for existing call sites
        public static readonly Color Paper = Rgb(247, 245, 232);
        public static readonly Color PaperGood = Rgb(20, 105, 55);
        public static readonly Color PaperBad = Rgb(160, 35, 35);
        public static readonly Color TextMain = Rgb(242, 245, 250);
        public static readonly Color TextMuted = Rgb(184, 173, 148);
        public static readonly Color Good = Rgb(77, 204, 122);
        public static readonly Color Bad = Rgb(255, 97, 97);
        public static readonly Color Track = Rgb(11, 10, 8);
        public static readonly Color Border = Rgb(138, 128, 105);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.85f);

        // Type scale (reference units). Caption is the floor: nothing smaller than this.
        public const int Caption = 18, Body = 22, BodyStrong = 24, Title = 28, Heading = 40, Display = 56;

        private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        private static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        private static float Luminance(Color c)
        {
            float Channel(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Channel(c.r) + 0.7152f * Channel(c.g) + 0.0722f * Channel(c.b);
        }

        private static float Contrast(Color a, Color b)
        {
            var la = Luminance(a); var lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>Text colour (ink or white) for a coloured surface; darkens the surface when neither reaches 4.5:1.</summary>
        public static Color OnColor(ref Color background)
        {
            for (var i = 0; ; i++)
            {
                var ink = Contrast(background, Ink); var white = Contrast(background, Color.white);
                if (Mathf.Max(ink, white) >= 4.5f || i >= 8) return ink >= white ? Ink : Color.white;
                background = new Color(background.r * 0.85f, background.g * 0.85f, background.b * 0.85f, background.a);
            }
        }

        public static RectTransform Rect(Transform parent, string name, UiAnchor a, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Place(rt, a, x, y, w, h);
            return rt;
        }

        public static void Place(RectTransform rt, UiAnchor a, float x, float y, float w, float h)
        {
            Vector2 min, max, pivot;
            switch (a)
            {
                case UiAnchor.TL: min = max = pivot = new Vector2(0f, 1f); break;
                case UiAnchor.TR: min = max = pivot = new Vector2(1f, 1f); break;
                case UiAnchor.BL: min = max = pivot = new Vector2(0f, 0f); break;
                case UiAnchor.BR: min = max = pivot = new Vector2(1f, 0f); break;
                case UiAnchor.TC: min = max = pivot = new Vector2(0.5f, 1f); break;
                case UiAnchor.BC: min = max = pivot = new Vector2(0.5f, 0f); break;
                case UiAnchor.C: min = max = pivot = new Vector2(0.5f, 0.5f); break;
                default:
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                    rt.offsetMin = new Vector2(x, y); rt.offsetMax = new Vector2(-w, -h);
                    return;
            }
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
            var signY = (a == UiAnchor.TL || a == UiAnchor.TR || a == UiAnchor.TC) ? -1f : 1f;
            var signX = (a == UiAnchor.TR || a == UiAnchor.BR) ? -1f : 1f;
            rt.anchoredPosition = new Vector2(x * signX, y * signY);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static Image Box(Transform parent, string name, Color color, UiAnchor a, float x, float y, float w, float h)
        {
            var rt = Rect(parent, name, a, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        /// <summary>Rounded surface (9-slice sprite generated at runtime).</summary>
        public static Image Card(Transform parent, string name, Color color, UiAnchor a, float x, float y, float w, float h, int radius = 16)
        {
            var img = Box(parent, name, color, a, x, y, w, h);
            Round(img, radius);
            return img;
        }

        public static void Round(Image img, int radius)
        {
            img.sprite = V4Sprites.Rounded(radius);
            img.type = Image.Type.Sliced;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align, UiAnchor a, float x, float y, float w, float h, FontStyle style = FontStyle.Normal)
        {
            var rt = Rect(parent, "Text", a, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Top-anchored text whose height follows its content. Returns the height used, to stack the next item.</summary>
        public static float Flow(Transform parent, string text, int size, Color color, float x, float y, float width, FontStyle style = FontStyle.Normal)
        {
            var t = Label(parent, text, size, color, TextAnchor.UpperLeft, UiAnchor.TL, x, y, width, size * 2f, style);
            var height = Mathf.Ceil(t.preferredHeight) + 4f;
            t.rectTransform.sizeDelta = new Vector2(width, height);
            return height;
        }

        /// <summary>Shrinks a one-line label down to the floor size instead of cutting it.</summary>
        public static Text Fit(Text t, int min = Caption)
        {
            t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = t.fontSize;
            return t;
        }

        /// <summary>Vertical scroll area. Fill the returned content and then set its height with <see cref="SetHeight"/>.</summary>
        public static RectTransform Scroll(Transform parent, string name, UiAnchor a, float x, float y, float w, float h)
        {
            var view = Box(parent, name, new Color(0f, 0f, 0f, 0.001f), a, x, y, w, h);
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            var content = Rect(view.transform, "Content", UiAnchor.TL, 0, 0, w, h);
            scroll.viewport = view.rectTransform; scroll.content = content;
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40f;
            return content;
        }

        /// <summary>Sets the content height and shows a thin position bar when it does not fit.</summary>
        public static void SetHeight(RectTransform content, float height)
        {
            var view = (RectTransform)content.parent;
            var viewHeight = view.sizeDelta.y;
            content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(height, viewHeight));
            if (height <= viewHeight + 1f) return;
            var scroll = view.GetComponent<ScrollRect>();
            var track = Box(view, "Bar", Track, UiAnchor.TR, 0, 0, 8, viewHeight);
            var handle = Box(track.transform, "Handle", Border, UiAnchor.Stretch, 0, 0, 0, 0);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform; bar.targetGraphic = handle; bar.direction = Scrollbar.Direction.BottomToTop;
            var navigation = bar.navigation; navigation.mode = Navigation.Mode.None; bar.navigation = navigation;
            scroll.verticalScrollbar = bar;
        }

        public static Button Btn(Transform parent, string text, int size, Color bg, Color fg, UiAnchor a, float x, float y, float w, float h, UnityAction onClick)
        {
            var img = Card(parent, "Btn " + text, bg, a, x, y, w, h, 10);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            // The tint multiplies the base colour: resting slightly dimmed leaves room to light up on hover.
            colors.normalColor = new Color(0.9f, 0.9f, 0.9f); colors.highlightedColor = Color.white; colors.selectedColor = Color.white; colors.pressedColor = new Color(0.72f, 0.72f, 0.72f);
            // Disabled buttons are restyled (see V4ButtonStyle) instead of faded, so their text stays readable.
            colors.disabledColor = Color.white;
            btn.colors = colors;
            var t = Label(img.transform, text, size, fg, TextAnchor.MiddleCenter, UiAnchor.Stretch, 4, 2, 4, 2, FontStyle.Bold);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Outline edge = null;
            if (bg == PanelLight || bg == Raised)
            {
                edge = img.gameObject.AddComponent<Outline>();
                edge.effectColor = Border; edge.effectDistance = new Vector2(2f, -2f);
            }
            img.gameObject.AddComponent<V4ButtonStyle>().Init(btn, img, t, edge);
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        public static InputField Input(Transform parent, string initial, int size, UiAnchor a, float x, float y, float w, float h, UnityAction<string> onEnd, string placeholder = null)
        {
            var img = Card(parent, "Input", Track, a, x, y, w, h, 10);
            var edge = img.gameObject.AddComponent<Outline>();
            edge.effectColor = Border; edge.effectDistance = new Vector2(2f, -2f);
            var field = img.gameObject.AddComponent<InputField>();
            var text = Label(img.transform, initial, size, TextMain, TextAnchor.MiddleLeft, UiAnchor.Stretch, 12, 2, 12, 2);
            text.raycastTarget = true;
            field.textComponent = text; field.targetGraphic = img;
            if (placeholder != null) field.placeholder = Label(img.transform, placeholder, size, TextMuted, TextAnchor.MiddleLeft, UiAnchor.Stretch, 12, 2, 12, 2);
            field.text = initial;
            var colors = field.colors; colors.selectedColor = new Color(3f, 3f, 3f); field.colors = colors;   // visible keyboard focus
            if (onEnd != null) field.onEndEdit.AddListener(onEnd);
            return field;
        }

        public static void Clear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }

        public static string Number(int v) => v.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        public static string Money(int v) => Number(v) + " CRIA Coin";
        /// <summary>Whole numbers without decimals ("2"); fractions only when they exist ("2,5").</summary>
        public static string Dec(decimal v) => v.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
    }

    /// <summary>Visual states of a button: keyboard focus ring and a readable disabled look.</summary>
    public sealed class V4ButtonStyle : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        /// <summary>Keeps the original colours when disabled (the button still carries information).</summary>
        public bool KeepColors;

        private Button _button;
        private Image _image;
        private Text _label;
        private Outline _edge;
        private Color _background, _foreground;
        private GameObject _ring;
        private bool _disabledLook;

        public void Init(Button button, Image image, Text label, Outline edge)
        {
            _button = button; _image = image; _label = label; _edge = edge;
        }

        private void LateUpdate() => Apply();

        public void Apply()
        {
            if (_button == null) return;
            var disabled = !_button.interactable && !KeepColors;
            if (disabled == _disabledLook) return;
            _disabledLook = disabled;
            if (disabled)
            {
                _background = _image.color; _foreground = _label.color;
                _image.color = V4Ui.Raised; _label.color = V4Ui.TextMuted;
                if (_edge == null) { _edge = gameObject.AddComponent<Outline>(); _edge.effectColor = V4Ui.Border; _edge.effectDistance = new Vector2(2f, -2f); }
                _edge.enabled = true;
            }
            else
            {
                _image.color = _background; _label.color = _foreground;
                if (_edge != null) _edge.enabled = _background == V4Ui.PanelLight || _background == V4Ui.Raised;
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (_ring == null)
            {
                var img = V4Ui.Box(transform, "FocusRing", Color.white, UiAnchor.Stretch, -6, -6, -6, -6);
                img.sprite = V4Sprites.Ring(); img.type = Image.Type.Sliced; img.raycastTarget = false;
                _ring = img.gameObject;
            }
            _ring.SetActive(true);
        }

        public void OnDeselect(BaseEventData eventData) { if (_ring != null) _ring.SetActive(false); }
    }
}
