using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PortCrane
{
    /// <summary>Small helpers so every panel shares one look.</summary>
    public static class UiKit
    {
        public static readonly Color Navy = new Color(0.05f, 0.08f, 0.12f, 0.975f), Slate = new Color(0.14f, 0.2f, 0.27f, 1f),
            Amber = new Color(1f, 0.72f, 0.2f), White = new Color(0.94f, 0.96f, 0.98f), Grey = new Color(0.62f, 0.7f, 0.78f),
            Green = new Color(0.36f, 0.84f, 0.54f), Red = new Color(0.95f, 0.35f, 0.3f);

        static Sprite rounded;
        static Sprite Rounded => rounded != null ? rounded : rounded = Resources.Load<Sprite>("UI/rounded");

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            if (GameBootstrap.IsXR) go.AddComponent<XRUIInputModule>();
            else go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static Canvas ScreenCanvas(string name, Camera cam, int order)
        {
            var c = NewCanvas(name);
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = 0.12f;
            c.sortingOrder = order;
            var s = c.gameObject.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.gameObject.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static Canvas WorldCanvas(string name, Vector2 size, float metresPerUnit, Camera cam)
        {
            var c = NewCanvas(name);
            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = cam;
            var rt = (RectTransform)c.transform;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * metresPerUnit;
            c.gameObject.AddComponent<GraphicRaycaster>();
            if (GameBootstrap.IsXR) c.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            return c;
        }

        static Canvas NewCanvas(string name)
        {
            var c = new GameObject(name, typeof(RectTransform)).AddComponent<Canvas>();
            c.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            return c;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Anchors a rect to one point of its parent and pivots on the same point.</summary>
        public static RectTransform Pin(RectTransform rt, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(string name, Transform parent, Color color)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A panel that stacks its children and grows to fit them.</summary>
        public static RectTransform Stack(string name, Transform parent, Color color, int padding, float spacing)
        {
            var img = Panel(name, parent, color);
            var v = img.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.spacing = spacing;
            v.childForceExpandHeight = false;
            v.childControlHeight = v.childControlWidth = true;
            img.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return img.rectTransform;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, FontStyles style = FontStyles.Normal)
        {
            var t = Rect("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size * GameBootstrap.Settings.textScale;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string label, Action onClick, bool primary)
        {
            var img = Panel("Button " + label, parent, primary ? Amber : Slate);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = colors.selectedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.pressedColor = new Color(0.6f, 0.6f, 0.6f);
            b.colors = colors;
            b.onClick.AddListener(() =>
            {
                GameBootstrap.Instance.Audio.Play("click");
                onClick();
            });
            var t = Text(img.transform, label, 25f, primary ? new Color(0.1f, 0.08f, 0.02f) : White, TextAlignmentOptions.Center, FontStyles.Bold);
            t.enableAutoSizing = true;
            t.fontSizeMax = 25f * GameBootstrap.Settings.textScale;
            t.fontSizeMin = 12f;
            Stretch(t.rectTransform, 12f);
            return b;
        }

        public static void Stretch(RectTransform rt, float margin)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.one * margin;
            rt.offsetMax = -Vector2.one * margin;
        }
    }
}
