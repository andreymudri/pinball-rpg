using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PinballRpg.Runtime
{
    /// Small helpers for building uGUI in code on the 720-wide virtual canvas.
    /// Coordinates match the old IMGUI layout: x from the left, y down from the top.
    public static class UiKit
    {
        public const float W = PxSpace.FieldWidth;

        static Font font;
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch (System.ArgumentException) { font = null; }
                return font;
            }
        }

        public static readonly Color Panel = new Color(0.13f, 0.14f, 0.2f, 0.95f);
        public static readonly Color ButtonColor = new Color(0.86f, 0.88f, 0.94f);
        public static readonly Color ButtonText = new Color(0.08f, 0.08f, 0.12f);

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();   // legacy Input Manager, touch included
        }

        /// A screen-space canvas scaled so it is always 720 units wide.
        public static RectTransform MakeCanvas(Transform parent, string name, int sortingOrder)
        {
            EnsureEventSystem();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, PxSpace.FieldHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        public static RectTransform MakeRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Text MakeText(Transform parent, string name, string text, int size, TextAnchor anchor,
                                    FontStyle style = FontStyle.Normal, bool wrap = false)
        {
            var t = MakeRect(parent, name).gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = anchor;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            return t;
        }

        public static Image MakeImage(Transform parent, string name, Color color, bool raycast = false)
        {
            var img = MakeRect(parent, name).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static RawImage MakeRaw(Transform parent, string name, Texture texture, Color tint)
        {
            var img = MakeRect(parent, name).gameObject.AddComponent<RawImage>();
            img.texture = texture;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        public static Button MakeButton(Transform parent, string name, string text, int size, UnityAction onClick,
                                        Color? tint = null, bool interactable = true, FontStyle style = FontStyle.Normal)
        {
            var img = MakeImage(parent, name, Color.white, raycast: true);
            var button = img.gameObject.AddComponent<Button>();
            // Selectable.Reset() only fills targetGraphic in the editor, so set it for player builds.
            button.targetGraphic = img;
            SetTint(button, tint ?? ButtonColor);
            button.onClick.AddListener(onClick);
            button.interactable = interactable;
            var label = MakeText(img.transform, "Label", text, size, TextAnchor.MiddleCenter, style);
            label.color = ButtonText;
            Stretch(label.rectTransform);
            return button;
        }

        /// A tappable portrait (or any texture).
        public static Button MakeTextureButton(Transform parent, string name, Texture texture, UnityAction onClick, Color tint)
        {
            var raw = MakeRaw(parent, name, texture, Color.white);
            raw.raycastTarget = true;
            var button = raw.gameObject.AddComponent<Button>();
            button.targetGraphic = raw;
            SetTint(button, tint);
            button.onClick.AddListener(onClick);
            return button;
        }

        public static void SetTint(Button button, Color tint)
        {
            var colors = button.colors;
            colors.normalColor = tint;
            colors.highlightedColor = tint;
            colors.selectedColor = tint;
            colors.pressedColor = new Color(tint.r * 0.75f, tint.g * 0.75f, tint.b * 0.75f, tint.a);
            colors.disabledColor = new Color(tint.r * 0.5f, tint.g * 0.5f, tint.b * 0.5f, 0.6f);
            button.colors = colors;
        }

        /// Vertical scroll area. Returns the content rect to fill; set its height with SetContentHeight.
        public static RectTransform MakeScroll(Transform parent, string name, out ScrollRect scroll)
        {
            var viewport = MakeImage(parent, name, new Color(0f, 0f, 0f, 0.01f), raycast: true);   // catches drags
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            var content = MakeRect(viewport.transform, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.content = content;
            return content;
        }

        public static void SetContentHeight(RectTransform content, float height) =>
            content.sizeDelta = new Vector2(0f, height);

        // ---- placement (canvas units) ---------------------------------------------

        /// x from the left, y down from the parent's top edge.
        public static void PlaceTop(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// y is the distance from the parent's bottom edge to the element's bottom.
        public static void PlaceBottom(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// Full width between x insets, from `top` below the top edge to `bottom` above the bottom edge.
        public static void PlaceBand(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Stretch(RectTransform rt) => PlaceBand(rt, 0f, 0f, 0f, 0f);
    }
}
