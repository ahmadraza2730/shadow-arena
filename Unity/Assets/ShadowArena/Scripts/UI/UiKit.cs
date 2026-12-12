using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace ShadowArena
{
    public static class UiKit
    {
        public static readonly Color Accent = new Color(1f, 0.72f, 0.2f);
        public static readonly Color TextColor = new Color(0.92f, 0.92f, 0.9f);
        public static readonly Color Dim = new Color(0.62f, 0.64f, 0.66f);
        public static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.1f, 0.9f);
        public static readonly Color ButtonColor = new Color(0.14f, 0.15f, 0.18f, 0.96f);

        static Font font;
        static Sprite rounded;

        public static Font UiFont()
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return font;
        }

        public static Sprite Rounded()
        {
            if (rounded != null && rounded.texture != null)
            {
                return rounded;
            }
            int size = 32;
            float radius = 8f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)), 0f);
                    float dy = Mathf.Max(Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)), 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            rounded = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
            return rounded;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }
            GameObject system = new GameObject("EventSystem");
            system.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            system.AddComponent<InputSystemUIInputModule>();
#else
            system.AddComponent<StandaloneInputModule>();
#endif
            Object.DontDestroyOnLoad(system);
        }

        public static GameObject FullscreenCanvas(string name, int order)
        {
            EnsureEventSystem();
            GameObject canvasObject = new GameObject(name);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            return canvasObject;
        }

        public static RectTransform Node(Transform parent, string name)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static Image Panel(Transform parent, Color color)
        {
            RectTransform rect = Node(parent, "Panel");
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Rounded();
            image.type = Image.Type.Sliced;
            image.color = color;
            return image;
        }

        public static Image Block(Transform parent, Color color)
        {
            RectTransform rect = Node(parent, "Block");
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(Transform parent, string text, int size, Color color)
        {
            RectTransform rect = Node(parent, "Label");
            Text label = rect.gameObject.AddComponent<Text>();
            label.font = UiFont();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.supportRichText = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(1f, -1f);
            return label;
        }

        public static LayoutElement Size(Component item, float minWidth, float minHeight, float flexibleWidth)
        {
            LayoutElement element = item.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = item.gameObject.AddComponent<LayoutElement>();
            }
            if (minWidth >= 0f)
            {
                element.minWidth = minWidth;
                element.preferredWidth = minWidth;
            }
            if (minHeight >= 0f)
            {
                element.minHeight = minHeight;
                element.preferredHeight = minHeight;
            }
            if (flexibleWidth >= 0f)
            {
                element.flexibleWidth = flexibleWidth;
            }
            return element;
        }

        public static Button Button(Transform parent, string text, int size, UnityAction onClick)
        {
            RectTransform rect = Node(parent, "Button");
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Rounded();
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            Button button = rect.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = new Color(0.27f, 0.24f, 0.16f, 0.98f);
            colors.pressedColor = Color.Lerp(Accent, Color.black, 0.3f);
            colors.selectedColor = ButtonColor;
            colors.disabledColor = new Color(0.1f, 0.1f, 0.12f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            Text label = Label(rect, text, size, TextColor);
            label.alignment = TextAnchor.MiddleCenter;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(10f, 0f);
            label.rectTransform.offsetMax = new Vector2(-10f, 0f);
            button.onClick.AddListener(delegate
            {
                Sfx.Play("ui_click");
                onClick();
            });
            Size(button, -1f, 40f, -1f);
            return button;
        }

        public static Text ButtonText(Button button)
        {
            return button.GetComponentInChildren<Text>();
        }

        public static RectTransform VBox(Transform parent, float spacing, int padding)
        {
            RectTransform rect = Node(parent, "VBox");
            VerticalLayoutGroup layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        public static RectTransform HBox(Transform parent, float spacing)
        {
            RectTransform rect = Node(parent, "HBox");
            HorizontalLayoutGroup layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
            return rect;
        }

        public static RectTransform Row(Transform parent, string name)
        {
            RectTransform row = HBox(parent, 10f);
            Text label = Label(row, name, 15, Dim);
            label.alignment = TextAnchor.MiddleLeft;
            Size(label, 190f, 32f, 0f);
            return row;
        }

        public static RectTransform ScrollArea(Transform parent)
        {
            RectTransform area = Node(parent, "Scroll");
            Stretch(area);
            ScrollRect scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            RectTransform viewport = Node(area, "Viewport");
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = VBox(viewport, 8f, 4);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(0f, 0f);
            content.offsetMax = new Vector2(-8f, 0f);
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
        }

        public static void Choice(Transform parent, string[] options, int selected, System.Action<int> onChange)
        {
            RectTransform box = HBox(parent, 6f);
            Size(box, -1f, 34f, 1f);
            int[] current = new int[] { Mathf.Clamp(selected, 0, options.Length - 1) };
            Text value = null;
            Button left = Button(box, "<", 18, delegate
            {
                current[0] = (current[0] + options.Length - 1) % options.Length;
                value.text = options[current[0]];
                onChange(current[0]);
            });
            Size(left, 40f, 34f, 0f);
            Image valueBack = Panel(box, new Color(1f, 1f, 1f, 0.06f));
            Size(valueBack, -1f, 34f, 1f);
            value = Label(valueBack.transform, options[current[0]], 15, TextColor);
            value.alignment = TextAnchor.MiddleCenter;
            Stretch(value.rectTransform);
            Button right = Button(box, ">", 18, delegate
            {
                current[0] = (current[0] + 1) % options.Length;
                value.text = options[current[0]];
                onChange(current[0]);
            });
            Size(right, 40f, 34f, 0f);
        }

        public static Slider SliderControl(Transform parent, float low, float high, float value, System.Action<float> onChange)
        {
            RectTransform box = HBox(parent, 10f);
            Size(box, -1f, 30f, 1f);
            RectTransform root = Node(box, "Slider");
            Size(root, -1f, 20f, 1f);
            Slider slider = root.gameObject.AddComponent<Slider>();
            Image background = Panel(root, new Color(1f, 1f, 1f, 0.1f));
            background.rectTransform.anchorMin = new Vector2(0f, 0.3f);
            background.rectTransform.anchorMax = new Vector2(1f, 0.7f);
            background.rectTransform.offsetMin = Vector2.zero;
            background.rectTransform.offsetMax = Vector2.zero;
            RectTransform fillArea = Node(root, "FillArea");
            fillArea.anchorMin = new Vector2(0f, 0.3f);
            fillArea.anchorMax = new Vector2(1f, 0.7f);
            fillArea.offsetMin = new Vector2(0f, 0f);
            fillArea.offsetMax = new Vector2(0f, 0f);
            Image fill = Panel(fillArea, Accent);
            fill.rectTransform.sizeDelta = Vector2.zero;
            RectTransform handleArea = Node(root, "HandleArea");
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(8f, 0f);
            handleArea.offsetMax = new Vector2(-8f, 0f);
            Image handle = Panel(handleArea, Color.white);
            handle.rectTransform.sizeDelta = new Vector2(16f, 0f);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = low;
            slider.maxValue = high;
            slider.value = value;
            Navigation navigation = slider.navigation;
            navigation.mode = Navigation.Mode.None;
            slider.navigation = navigation;
            Text label = Label(box, value.ToString("0.##"), 14, TextColor);
            Size(label, 48f, 20f, 0f);
            slider.onValueChanged.AddListener(delegate (float changed)
            {
                label.text = changed.ToString("0.##");
                onChange(changed);
            });
            return slider;
        }

        public static InputField TextInput(Transform parent, string placeholder, string text, int maxLength, System.Action<string> onChange)
        {
            Image back = Panel(parent, new Color(1f, 1f, 1f, 0.08f));
            Size(back, -1f, 36f, 1f);
            InputField input = back.gameObject.AddComponent<InputField>();
            Text hint = Label(back.transform, placeholder, 15, new Color(1f, 1f, 1f, 0.35f));
            hint.alignment = TextAnchor.MiddleLeft;
            Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(10f, 0f);
            Text value = Label(back.transform, "", 15, TextColor);
            value.alignment = TextAnchor.MiddleLeft;
            value.supportRichText = false;
            Stretch(value.rectTransform);
            value.rectTransform.offsetMin = new Vector2(10f, 0f);
            input.textComponent = value;
            input.placeholder = hint;
            input.characterLimit = maxLength;
            input.text = text;
            input.targetGraphic = back;
            input.onValueChanged.AddListener(delegate (string changed) { onChange(changed); });
            return input;
        }

        public static Image Bar(Transform parent, float fraction, Color color)
        {
            Image back = Panel(parent, new Color(1f, 1f, 1f, 0.08f));
            Size(back, -1f, 12f, 1f);
            Image fill = Panel(back.transform, color);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(fraction, 0.03f, 1f), 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            return fill;
        }

        public static string Hex(Color color)
        {
            return ColorUtility.ToHtmlStringRGB(color);
        }

        public static Texture2D RadialTexture(int size, Color edge, float start)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float amount = Mathf.Clamp01((distance - start) / (1.05f - start));
                    texture.SetPixel(x, y, new Color(edge.r, edge.g, edge.b, edge.a * amount * amount));
                }
            }
            texture.Apply();
            return texture;
        }

        public static void DestroyAll(List<GameObject> items)
        {
            foreach (GameObject item in items)
            {
                if (item != null)
                {
                    Object.Destroy(item);
                }
            }
            items.Clear();
        }
    }
}
