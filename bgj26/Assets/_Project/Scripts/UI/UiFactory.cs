using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Static helpers that build legacy uGUI widgets at runtime.
    /// Uses only built-in resources so no scene dependency is required.
    /// </summary>
    public static class UiFactory
    {
        private static Font _font;

        private static Font GetFont()
        {
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _font;
        }

        /// <summary>Creates a full-screen CanvasScaler overlay canvas.</summary>
        public static Canvas CreateCanvas(string name, Vector2 referenceResolution)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Creates a panel (RectTransform stretched between anchorMin and anchorMax).</summary>
        public static GameObject CreatePanel(Transform parent, string name,
                                             Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return go;
        }

        /// <summary>Creates a legacy Text label.</summary>
        public static Text CreateLabel(Transform parent, string name, string text, int fontSize = 16)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var label = go.AddComponent<Text>();
            label.font = GetFont();
            label.fontSize = fontSize;
            label.text = text;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Creates a legacy Button with a text child.</summary>
        public static Button CreateButton(Transform parent, string name, string label, int fontSize = 14)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(160f, 36f);

            var img = go.AddComponent<Image>();
            img.color = new Color(0.25f, 0.25f, 0.25f, 1f);

            var btn = go.AddComponent<Button>();
            var cs = btn.colors;
            cs.highlightedColor = new Color(0.4f, 0.4f, 0.4f, 1f);
            cs.pressedColor     = new Color(0.6f, 0.6f, 0.6f, 1f);
            btn.colors = cs;

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var trt = txtGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(4f, 2f);
            trt.offsetMax = new Vector2(-4f, -2f);

            var txt = txtGo.AddComponent<Text>();
            txt.font      = GetFont();
            txt.fontSize  = fontSize;
            txt.text      = label;
            txt.color     = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;

            return btn;
        }

        /// <summary>Creates a VerticalLayoutGroup container.</summary>
        public static VerticalLayoutGroup CreateVLayout(Transform parent, string name, float spacing = 4f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childForceExpandWidth  = false;
            layout.childForceExpandHeight = false;
            return layout;
        }

        /// <summary>Sets min/flexible height and flexible width 1 on a layout child.</summary>
        public static void AddLayoutElement(GameObject go, float minHeight, float flexibleHeight)
        {
            var le = go.AddComponent<LayoutElement>();
            le.minHeight      = minHeight;
            le.flexibleHeight = flexibleHeight;
            le.flexibleWidth  = 1f;
        }
    }
}
