using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace InterviewSimulator.UI
{
    public static class UiFactory
    {
        public static readonly Color Ink = Hex("#17233D");
        public static readonly Color InkSoft = Hex("#314466");
        public static readonly Color Muted = Hex("#71819B");
        public static readonly Color Paper = Hex("#FFF2C9");
        public static readonly Color Sky = Hex("#66D3F2");
        public static readonly Color SkyPale = Hex("#CFF5FF");
        public static readonly Color Red = Hex("#FF5C5C");
        public static readonly Color RedDark = Hex("#D8374D");
        public static readonly Color Yellow = Hex("#FFD447");
        public static readonly Color Lime = Hex("#7CE495");
        public static readonly Color Blue = Hex("#4D7CFE");
        public static readonly Color Green = Hex("#3ED3A3");
        public static readonly Color Purple = Hex("#9A75FF");
        public static readonly Color White = Hex("#FFFFFF");
        public static readonly Color Night = Hex("#17233D");
        public static readonly Color Steel = Hex("#294D8B");
        public static readonly Color SteelLight = Hex("#3563AE");
        public static readonly Color Ice = Hex("#DDF7FF");
        public static readonly Color Amber = Hex("#FFD447");
        public static readonly Color Crimson = Hex("#FF5A5F");
        public static readonly Color PaperInk = Hex("#22304A");
        public static readonly Color PaperMuted = Hex("#5B6780");

        private static readonly Dictionary<int, Sprite> RoundedSprites = new Dictionary<int, Sprite>();
        private static readonly Dictionary<int, Sprite> CutSprites = new Dictionary<int, Sprite>();
        private static readonly Dictionary<string, Sprite> GradientSprites = new Dictionary<string, Sprite>();
        private static Sprite radialGlowSprite;
        private static Font regularFont;
        private static Font boldFont;

        public static Color Hex(string hex)
        {
            Color color;
            if (!ColorUtility.TryParseHtmlString(hex, out color))
            {
                return Color.white;
            }
            return color;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static void RegisterFontPair(Font regular, Font bold)
        {
            regularFont = regular;
            boldFont = bold;
        }

        private static void ApplyTypeface(Text text, Font requestedFont, FontStyle requestedStyle)
        {
            bool wantsBold = requestedStyle == FontStyle.Bold || requestedStyle == FontStyle.BoldAndItalic;
            bool canUseRealBold = wantsBold &&
                                  boldFont != null &&
                                  (regularFont == null || ReferenceEquals(requestedFont, regularFont));
            if (canUseRealBold)
            {
                text.font = boldFont;
                text.fontStyle = requestedStyle == FontStyle.BoldAndItalic ? FontStyle.Italic : FontStyle.Normal;
                return;
            }

            text.font = requestedFont;
            text.fontStyle = requestedStyle;
        }

        private static void ConfigureButtonLabel(Text text, int fontSize)
        {
            text.supportRichText = true;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(fontSize, Mathf.Max(9, Mathf.RoundToInt(fontSize * 0.76f)));
            text.resizeTextMaxSize = fontSize;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
        {
            RectTransform rect = CreateRect(parent, name);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform Stretch(Transform parent, string name, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            RectTransform rect = CreateRect(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        public static Image Image(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            RectTransform rect = Place(parent, name, x, y, width, height);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image SpriteImage(Transform parent, string name, float x, float y, float width, float height, Sprite sprite, Color tint, bool preserveAspect = true)
        {
            Image image = Image(parent, name, x, y, width, height, tint);
            image.sprite = sprite;
            image.preserveAspect = preserveAspect;
            return image;
        }

        public static RectTransform Panel(
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            Color fill,
            Color? border = null,
            float borderWidth = 0f,
            bool shadow = false,
            float shadowOffset = 6f,
            float radius = -1f)
        {
            RectTransform root = Place(parent, name, x, y, width, height);
            float resolvedRadius = ResolveRadius(width, height, radius);
            Image background = root.gameObject.AddComponent<Image>();
            ApplyRounded(background, resolvedRadius);
            background.color = borderWidth > 0f ? (border ?? Ink) : fill;
            background.raycastTarget = false;

            if (shadow)
            {
                Image shadowImage = Stretch(root, "Shadow").gameObject.AddComponent<Image>();
                ApplyRounded(shadowImage, resolvedRadius);
                RectTransform shadowRect = shadowImage.rectTransform;
                shadowRect.offsetMin = new Vector2(shadowOffset, -shadowOffset);
                shadowRect.offsetMax = new Vector2(shadowOffset, -shadowOffset);
                shadowImage.color = WithAlpha(Ink, 0.5f);
                shadowImage.raycastTarget = false;
                shadowImage.transform.SetAsFirstSibling();
            }

            RectTransform content = Stretch(root, "Fill", borderWidth, borderWidth, borderWidth, borderWidth);
            Image fillImage = content.gameObject.AddComponent<Image>();
            ApplyRounded(fillImage, Mathf.Max(2f, resolvedRadius - borderWidth));
            fillImage.color = fill;
            fillImage.raycastTarget = false;
            return content;
        }

        public static RectTransform CutPanel(
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            Color fill,
            Color? border = null,
            float borderWidth = 1f,
            bool shadow = false,
            float shadowOffset = 7f,
            int cut = 18)
        {
            RectTransform root = Place(parent, name, x, y, width, height);
            Image frame = root.gameObject.AddComponent<Image>();
            ApplyCut(frame, cut);
            frame.color = borderWidth > 0f ? (border ?? WithAlpha(White, 0.16f)) : fill;
            frame.raycastTarget = false;

            if (shadow)
            {
                Image shadowImage = Stretch(root, "Shadow").gameObject.AddComponent<Image>();
                ApplyCut(shadowImage, cut);
                RectTransform shadowRect = shadowImage.rectTransform;
                shadowRect.offsetMin = new Vector2(shadowOffset, -shadowOffset);
                shadowRect.offsetMax = new Vector2(shadowOffset, -shadowOffset);
                shadowImage.color = WithAlpha(Night, 0.58f);
                shadowImage.raycastTarget = false;
                shadowImage.transform.SetAsFirstSibling();
            }

            RectTransform content = Stretch(root, "Fill", borderWidth, borderWidth, borderWidth, borderWidth);
            Image fillImage = content.gameObject.AddComponent<Image>();
            ApplyCut(fillImage, Mathf.Max(4, cut - Mathf.RoundToInt(borderWidth)));
            fillImage.color = fill;
            fillImage.raycastTarget = false;
            return content;
        }

        public static Text Text(
            Transform parent,
            string name,
            string value,
            float x,
            float y,
            float width,
            float height,
            int fontSize,
            Color color,
            Font font,
            TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal,
            float lineSpacing = 1.08f)
        {
            RectTransform rect = Place(parent, name, x, y, width, height);
            Text text = rect.gameObject.AddComponent<Text>();
            ApplyTypeface(text, font, style);
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            text.lineSpacing = lineSpacing;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(
            Transform parent,
            string name,
            string label,
            float x,
            float y,
            float width,
            float height,
            Color fill,
            Color textColor,
            Font font,
            UnityAction onClick,
            int fontSize = 18,
            bool shadow = true,
            Color? border = null,
            TextAnchor alignment = TextAnchor.MiddleCenter,
            float radius = -1f)
        {
            RectTransform frame = Place(parent, name, x, y, width, height);
            float resolvedRadius = ResolveRadius(width, height, radius);
            if (border.HasValue)
            {
                Image borderImage = frame.gameObject.AddComponent<Image>();
                ApplyRounded(borderImage, resolvedRadius);
                borderImage.color = border.Value;
                borderImage.raycastTarget = false;
            }

            if (shadow)
            {
                Image shadowImage = Stretch(frame, "Shadow").gameObject.AddComponent<Image>();
                ApplyRounded(shadowImage, resolvedRadius);
                shadowImage.rectTransform.offsetMin = new Vector2(5f, -7f);
                shadowImage.rectTransform.offsetMax = new Vector2(5f, -7f);
                shadowImage.color = WithAlpha(Ink, 0.56f);
                shadowImage.raycastTarget = false;
            }

            float inset = border.HasValue ? 2f : 0f;
            RectTransform root = Stretch(frame, "Clickable", inset, inset, inset, inset);
            Image image = root.gameObject.AddComponent<Image>();
            ApplyRounded(image, Mathf.Max(2f, resolvedRadius - inset));
            image.color = fill;
            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.96f);
            colors.pressedColor = new Color(0.9f, 0.92f, 0.96f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.8f, 0.82f, 0.86f, 0.55f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            Text text = Stretch(root, "Label").gameObject.AddComponent<Text>();
            ApplyTypeface(text, font, FontStyle.Bold);
            text.text = label;
            text.fontSize = fontSize;
            text.color = textColor;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.lineSpacing = 1.05f;
            text.raycastTarget = false;
            ConfigureButtonLabel(text, fontSize);
            RectTransform textRect = text.rectTransform;
            float verticalPadding = Mathf.Clamp((height - inset * 2f - fontSize * 1.45f) * 0.5f, 2f, 6f);
            textRect.offsetMin = new Vector2(14f, verticalPadding);
            textRect.offsetMax = new Vector2(-14f, -verticalPadding);
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            ButtonMotion motion = frame.gameObject.AddComponent<ButtonMotion>();
            motion.Target = frame;
            return button;
        }

        public static Button CutButton(
            Transform parent,
            string name,
            string label,
            float x,
            float y,
            float width,
            float height,
            Color fill,
            Color textColor,
            Font font,
            UnityAction onClick,
            int fontSize = 18,
            bool shadow = true,
            Color? border = null,
            TextAnchor alignment = TextAnchor.MiddleCenter,
            int cut = 16)
        {
            RectTransform frame = Place(parent, name, x, y, width, height);
            Image borderImage = frame.gameObject.AddComponent<Image>();
            ApplyCut(borderImage, cut);
            borderImage.color = border ?? WithAlpha(White, 0.22f);
            borderImage.raycastTarget = false;

            if (shadow)
            {
                Image shadowImage = Stretch(frame, "Shadow").gameObject.AddComponent<Image>();
                ApplyCut(shadowImage, cut);
                shadowImage.rectTransform.offsetMin = new Vector2(7f, -8f);
                shadowImage.rectTransform.offsetMax = new Vector2(7f, -8f);
                shadowImage.color = WithAlpha(Night, 0.72f);
                shadowImage.raycastTarget = false;
                shadowImage.transform.SetAsFirstSibling();
            }

            RectTransform root = Stretch(frame, "Clickable", 2f, 2f, 2f, 2f);
            Image image = root.gameObject.AddComponent<Image>();
            ApplyCut(image, Mathf.Max(4, cut - 2));
            image.color = fill;
            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.86f, 0.9f, 0.94f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.6f, 0.64f, 0.68f, 0.5f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            Text text = Stretch(root, "Label").gameObject.AddComponent<Text>();
            ApplyTypeface(text, font, FontStyle.Bold);
            text.text = label;
            text.fontSize = fontSize;
            text.color = textColor;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.lineSpacing = 1.05f;
            text.supportRichText = true;
            text.raycastTarget = false;
            ConfigureButtonLabel(text, fontSize);
            RectTransform textRect = text.rectTransform;
            float verticalPadding = Mathf.Clamp((height - 4f - fontSize * 1.45f) * 0.5f, 2f, 6f);
            textRect.offsetMin = new Vector2(18f, verticalPadding);
            textRect.offsetMax = new Vector2(-16f, -verticalPadding);
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            ButtonMotion motion = frame.gameObject.AddComponent<ButtonMotion>();
            motion.Target = frame;
            return button;
        }

        public static Image GradientImage(
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            Color start,
            Color end,
            bool horizontal = false)
        {
            string key = ColorUtility.ToHtmlStringRGBA(start) + "_" + ColorUtility.ToHtmlStringRGBA(end) + (horizontal ? "H" : "V");
            Sprite sprite;
            if (!GradientSprites.TryGetValue(key, out sprite))
            {
                sprite = CreateGradientSprite(start, end, horizontal);
                GradientSprites[key] = sprite;
            }
            Image image = Image(parent, name, x, y, width, height, Color.white);
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Simple;
            return image;
        }

        public static Image RadialGlowImage(
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            Color color)
        {
            if (radialGlowSprite == null)
            {
                radialGlowSprite = CreateRadialGlowSprite();
            }
            Image image = Image(parent, name, x, y, width, height, color);
            image.sprite = radialGlowSprite;
            image.type = UnityEngine.UI.Image.Type.Simple;
            return image;
        }

        public static void Reveal(Component target, float delay = 0f, Vector2? offset = null, float duration = 0.28f)
        {
            if (target == null)
            {
                return;
            }
            UiReveal reveal = target.gameObject.AddComponent<UiReveal>();
            reveal.Delay = delay;
            reveal.Duration = duration;
            reveal.Offset = offset ?? new Vector2(0f, 20f);
        }

        public static void FadeIn(Component target, float duration = 0.16f)
        {
            if (target == null)
            {
                return;
            }
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = target.gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = 0f;
            UiFadeIn fade = target.gameObject.AddComponent<UiFadeIn>();
            fade.Bind(group, duration);
        }

        public static void DismissOverlay(GameObject target, float duration = 0.15f)
        {
            if (target == null || target.GetComponent<UiExitMotion>() != null)
            {
                return;
            }
            UiExitMotion exit = target.AddComponent<UiExitMotion>();
            exit.Begin(duration);
        }

        public static void SetButtonLabel(Button button, string value)
        {
            Text text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.text = value;
            }
        }

        private static float ResolveRadius(float width, float height, float requested)
        {
            float shortest = Mathf.Min(width, height);
            if (requested >= 0f)
            {
                return Mathf.Min(requested, shortest * 0.5f);
            }
            if (shortest <= 38f)
            {
                return Mathf.Max(2f, shortest * 0.16f);
            }
            return Mathf.Clamp(shortest * 0.05f, 3f, 7f);
        }

        private static void ApplyRounded(Image image, float radius)
        {
            if (radius <= 0.75f)
            {
                image.sprite = null;
                image.type = UnityEngine.UI.Image.Type.Simple;
                return;
            }
            int pixelRadius = Mathf.Clamp(Mathf.RoundToInt(radius), 2, 28);
            Sprite sprite;
            if (!RoundedSprites.TryGetValue(pixelRadius, out sprite))
            {
                sprite = CreateRoundedSprite(pixelRadius);
                RoundedSprites[pixelRadius] = sprite;
            }
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
        }

        private static Sprite CreateRoundedSprite(int radius)
        {
            radius *= 2;
            int size = radius * 2 + 6;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "RoundedRect_" + radius;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;
            float core = half - radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - half);
                    float py = Mathf.Abs(y + 0.5f - half);
                    float dx = Mathf.Max(px - core, 0f);
                    float dy = Mathf.Max(py - core, 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                200f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static void ApplyCut(Image image, int cut)
        {
            cut = Mathf.Clamp(cut, 4, 32);
            Sprite sprite;
            if (!CutSprites.TryGetValue(cut, out sprite))
            {
                sprite = CreateCutSprite(cut);
                CutSprites[cut] = sprite;
            }
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
        }

        private static Sprite CreateCutSprite(int cut)
        {
            cut *= 2;
            int size = cut * 2 + 18;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "CutPanel_" + cut;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;
            float core = half - cut;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - half);
                    float py = Mathf.Abs(y + 0.5f - half);
                    float dx = Mathf.Max(px - core, 0f);
                    float dy = Mathf.Max(py - core, 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(cut - distance + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            float borderPx = cut + 4f;
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                200f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(borderPx, borderPx, borderPx, borderPx));
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Sprite CreateGradientSprite(Color start, Color end, bool horizontal)
        {
            int width = horizontal ? 256 : 2;
            int height = horizontal ? 2 : 256;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "Gradient";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t = horizontal ? (x + 0.5f) / width : (y + 0.5f) / height;
                    pixels[y * width + x] = Color.Lerp(start, end, t);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Sprite CreateRadialGlowSprite()
        {
            const int size = 256;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "RadialGlow";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, falloff);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }

    public static class UiSettings
    {
        public static float MotionScale = 1f;
        public static float PerformanceSpeed = 1f;
        public static int PerformanceTier = 1;
        public static float SfxVolume = 0.75f;
        public static float MusicVolume = 0.55f;
        public static bool HoverInspectEnabled = true;
        public static bool Fullscreen;
        public static int ResolutionWidth = 1440;
        public static int ResolutionHeight = 900;

        public static float Pace(float baseSeconds)
        {
            return baseSeconds / Mathf.Clamp(PerformanceSpeed, 0.7f, 1.4f);
        }

        public static void ResetToDefaults()
        {
            MotionScale = 1f;
            PerformanceSpeed = 1f;
            PerformanceTier = 1;
            SfxVolume = 0.75f;
            MusicVolume = 0.55f;
            HoverInspectEnabled = true;
            Fullscreen = false;
            ResolutionWidth = 1440;
            ResolutionHeight = 900;
        }
    }

    public enum UiSoundCue
    {
        Hover,
        Click,
        CardGrab,
        CardReady,
        CardRelease,
        CardReturn,
        ReactionApproving,
        ReactionCurious,
        ReactionSkeptical,
        ReactionAlarmed,
        ReactionDispleased,
        Impact
    }

    public enum UiMusicMode
    {
        None,
        Lobby,
        Interview
    }

    public sealed class UiAudioBus : MonoBehaviour
    {
        private const float MusicMasterGain = 0.58f;
        private const float MusicFadeOutSeconds = 0.28f;
        private const float MusicFadeInSeconds = 0.72f;

        private static UiAudioBus instance;
        private readonly Dictionary<UiSoundCue, AudioClip> clips = new Dictionary<UiSoundCue, AudioClip>();
        private AudioSource source;
        private AudioSource musicSource;
        private AudioClip lobbyMusic;
        private AudioClip interviewMusic;
        private UiMusicMode musicMode = UiMusicMode.None;
        private UiMusicMode musicTarget = UiMusicMode.None;
        private bool musicSwitching;
        private bool musicUpdating;
        private float musicGain;

        public static void Play(UiSoundCue cue, float gain = 1f)
        {
            if (UiSettings.SfxVolume <= 0.002f)
            {
                return;
            }
            UiAudioBus bus = EnsureInstance();
            AudioClip clip;
            if (bus.clips.TryGetValue(cue, out clip) && clip != null)
            {
                bus.source.PlayOneShot(clip, gain * UiSettings.SfxVolume);
            }
        }

        public static void PlayMusic(UiMusicMode mode)
        {
            EnsureInstance().RequestMusic(mode);
        }

        public static void RefreshMusicVolume()
        {
            if (instance != null && instance.musicSource != null)
            {
                instance.musicSource.volume = instance.musicGain * Mathf.Clamp01(UiSettings.MusicVolume) * MusicMasterGain;
            }
        }

        private static UiAudioBus EnsureInstance()
        {
            if (instance != null)
            {
                return instance;
            }
            UiAudioBus existing = FindObjectOfType<UiAudioBus>();
            if (existing == null)
            {
                GameObject host = new GameObject("UiAudioBus");
                existing = host.AddComponent<UiAudioBus>();
            }
            instance = existing;
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.ignoreListenerPause = true;
            musicSource.volume = 0f;
            lobbyMusic = Resources.Load<AudioClip>("Audio/bgm_lobby");
            interviewMusic = Resources.Load<AudioClip>("Audio/bgm_interview");
            RegisterClip(UiSoundCue.Hover, "ui_hover", 620f, 760f, 0.045f, 0.16f, false);
            RegisterClip(UiSoundCue.Click, "ui_click", 390f, 590f, 0.085f, 0.34f, false);
            RegisterClip(UiSoundCue.CardGrab, "card_grab", 210f, 330f, 0.07f, 0.3f, true);
            RegisterClip(UiSoundCue.CardReady, "card_ready", 640f, 940f, 0.13f, 0.32f, false);
            RegisterClip(UiSoundCue.CardRelease, "card_release", 360f, 820f, 0.12f, 0.36f, true);
            RegisterClip(UiSoundCue.CardReturn, "card_return", 380f, 190f, 0.1f, 0.24f, true);
            RegisterClip(UiSoundCue.ReactionApproving, "reaction_approving", 520f, 780f, 0.19f, 0.28f, false);
            RegisterClip(UiSoundCue.ReactionCurious, "reaction_curious", 430f, 650f, 0.16f, 0.24f, false);
            RegisterClip(UiSoundCue.ReactionSkeptical, "reaction_skeptical", 310f, 190f, 0.19f, 0.26f, false);
            RegisterClip(UiSoundCue.ReactionAlarmed, "reaction_alarmed", 250f, 620f, 0.1f, 0.3f, true);
            RegisterClip(UiSoundCue.ReactionDispleased, "reaction_displeased", 180f, 95f, 0.23f, 0.34f, true);
            RegisterClip(UiSoundCue.Impact, "impact", 110f, 52f, 0.22f, 0.52f, true);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            AudioListener.volume = hasFocus ? 1f : 0f;
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused)
            {
                AudioListener.volume = 0f;
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                AudioListener.volume = 1f;
            }
        }

        private void Update()
        {
            if (musicSource == null || !musicUpdating)
            {
                return;
            }

            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (musicSwitching)
            {
                musicGain = Mathf.MoveTowards(musicGain, 0f, delta / MusicFadeOutSeconds);
                if (musicGain <= 0.0001f)
                {
                    SwitchMusicTrack(musicTarget);
                    musicSwitching = false;
                }
            }
            else if (musicMode != UiMusicMode.None)
            {
                musicGain = Mathf.MoveTowards(musicGain, 1f, delta / MusicFadeInSeconds);
            }

            musicSource.volume = musicGain * Mathf.Clamp01(UiSettings.MusicVolume) * MusicMasterGain;
            if (!musicSwitching && (musicMode == UiMusicMode.None || musicGain >= 0.9999f))
            {
                musicUpdating = false;
            }
        }

        private void RequestMusic(UiMusicMode mode)
        {
            if (musicTarget == mode && (musicSwitching || musicMode == mode && musicSource.isPlaying))
            {
                return;
            }
            musicTarget = mode;
            musicSwitching = true;
            musicUpdating = true;
        }

        private void SwitchMusicTrack(UiMusicMode mode)
        {
            if (mode == UiMusicMode.None)
            {
                musicSource.Stop();
                musicSource.clip = null;
                musicMode = UiMusicMode.None;
                musicTarget = UiMusicMode.None;
                musicGain = 0f;
                return;
            }

            AudioClip nextClip = mode == UiMusicMode.Lobby ? lobbyMusic : interviewMusic;
            if (nextClip == null)
            {
                musicSource.Stop();
                musicSource.clip = null;
                musicMode = UiMusicMode.None;
                musicTarget = UiMusicMode.None;
                musicGain = 0f;
                return;
            }

            if (musicMode != mode || musicSource.clip != nextClip || !musicSource.isPlaying)
            {
                musicSource.Stop();
                musicSource.clip = nextClip;
                musicSource.loop = true;
                musicSource.time = 0f;
                musicSource.Play();
                musicMode = mode;
            }
            musicGain = 0f;
        }

        private void RegisterClip(
            UiSoundCue cue,
            string resourceName,
            float fallbackFromFrequency,
            float fallbackToFrequency,
            float fallbackDuration,
            float fallbackGain,
            bool fallbackTextured)
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/" + resourceName);
            clips[cue] = clip != null
                ? clip
                : MakeClip(cue, fallbackFromFrequency, fallbackToFrequency, fallbackDuration, fallbackGain, fallbackTextured);
        }

        private static AudioClip MakeClip(
            UiSoundCue cue,
            float fromFrequency,
            float toFrequency,
            float duration,
            float gain,
            bool textured)
        {
            const int sampleRate = 44100;
            int count = Mathf.Max(32, Mathf.CeilToInt(duration * sampleRate));
            float[] data = new float[count];
            float phase = 0f;
            uint noiseState = (uint)(1973 + (int)cue * 977);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float attack = Mathf.Clamp01(t / 0.08f);
                float envelope = attack * Mathf.Pow(1f - t, 1.65f);
                float frequency = Mathf.Lerp(fromFrequency, toFrequency, t * t);
                phase += frequency / sampleRate;
                float wave = Mathf.Sin(phase * Mathf.PI * 2f) * 0.78f +
                             Mathf.Sin(phase * Mathf.PI * 4f) * 0.14f;
                if (textured)
                {
                    noiseState = noiseState * 1664525u + 1013904223u;
                    float noise = ((noiseState >> 8) & 0xffff) / 32767.5f - 1f;
                    wave = wave * 0.72f + noise * 0.28f * (1f - t * 0.55f);
                }
                data[i] = Mathf.Clamp(wave * envelope * gain, -0.82f, 0.82f);
            }
            AudioClip clip = AudioClip.Create("UI_" + cue, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    public sealed class AmbientStageMotion : MonoBehaviour
    {
        public RectTransform[] Drifts;
        public CanvasGroup[] DriftGroups;
        public RectTransform[] Shafts;
        public CanvasGroup[] ShaftGroups;
        private Vector2[] driftOrigins;
        private Vector2[] driftAmplitudes;
        private float[] driftPhases;
        private float[] driftSpeeds;
        private float[] driftBaseAlpha;
        private Vector2[] shaftOrigins;
        private Vector3[] shaftBaseScale;
        private float[] shaftBaseAlpha;
        private int activeDriftCount;
        private int activeShaftCount;

        public void Bind(
            RectTransform[] drifts,
            CanvasGroup[] driftGroups,
            RectTransform[] shafts,
            CanvasGroup[] shaftGroups)
        {
            Drifts = drifts;
            DriftGroups = driftGroups;
            Shafts = shafts;
            ShaftGroups = shaftGroups;
            int driftCount = drifts == null ? 0 : drifts.Length;
            driftOrigins = new Vector2[driftCount];
            driftAmplitudes = new Vector2[driftCount];
            driftPhases = new float[driftCount];
            driftSpeeds = new float[driftCount];
            driftBaseAlpha = new float[driftCount];
            for (int i = 0; i < driftCount; i++)
            {
                driftOrigins[i] = drifts[i].anchoredPosition;
                driftAmplitudes[i] = new Vector2(10f + (i % 4) * 4f, 15f + (i % 3) * 7f);
                driftPhases[i] = i * 1.137f;
                driftSpeeds[i] = 0.22f + (i % 5) * 0.043f;
                driftBaseAlpha[i] = driftGroups[i].alpha;
            }
            int shaftCount = shafts == null ? 0 : shafts.Length;
            shaftOrigins = new Vector2[shaftCount];
            shaftBaseScale = new Vector3[shaftCount];
            shaftBaseAlpha = new float[shaftCount];
            for (int i = 0; i < shaftCount; i++)
            {
                shaftOrigins[i] = shafts[i].anchoredPosition;
                shaftBaseScale[i] = shafts[i].localScale;
                shaftBaseAlpha[i] = shaftGroups[i].alpha;
            }
            ApplyPerformanceBudget(true);
        }

        private float nextAmbientUpdate;

        private void ApplyPerformanceBudget(bool writeHiddenElements)
        {
            activeDriftCount = Mathf.Min(
                Drifts == null ? 0 : Drifts.Length,
                UiSettings.PerformanceTier <= 0 ? 7 : UiSettings.PerformanceTier == 1 ? 10 : 14);
            activeShaftCount = Mathf.Min(
                Shafts == null ? 0 : Shafts.Length,
                UiSettings.PerformanceTier <= 0 ? 2 : 3);
            if (!writeHiddenElements)
            {
                return;
            }
            if (DriftGroups != null)
            {
                for (int i = activeDriftCount; i < DriftGroups.Length; i++)
                {
                    if (DriftGroups[i] != null)
                    {
                        DriftGroups[i].alpha = 0f;
                    }
                }
            }
            if (ShaftGroups != null)
            {
                for (int i = activeShaftCount; i < ShaftGroups.Length; i++)
                {
                    if (ShaftGroups[i] != null)
                    {
                        ShaftGroups[i].alpha = 0f;
                    }
                }
            }
        }

        private void Update()
        {
            // Ambient decoration can update less often without throttling input or card motion.
            if (UiSettings.PerformanceTier <= 0 && Time.unscaledTime < nextAmbientUpdate)
            {
                return;
            }
            nextAmbientUpdate = Time.unscaledTime + 0.032f;
            float motion = Mathf.Lerp(0.38f, 1.16f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            float now = Time.unscaledTime;
            ApplyPerformanceBudget(false);
            if (Drifts != null)
            {
                for (int i = 0; i < activeDriftCount; i++)
                {
                    float phase = now * driftSpeeds[i] + driftPhases[i];
                    float slow = Mathf.Sin(phase);
                    float cross = Mathf.Sin(phase * 0.47f + i * 0.71f);
                    Drifts[i].anchoredPosition = driftOrigins[i] + new Vector2(
                        slow * driftAmplitudes[i].x,
                        cross * driftAmplitudes[i].y) * motion;
                    if (DriftGroups[i] != null)
                    {
                        float shimmer = 0.72f + 0.28f * Mathf.Sin(phase * 1.73f + i * 0.9f);
                        DriftGroups[i].alpha = driftBaseAlpha[i] * shimmer * Mathf.Lerp(0.8f, 1f, motion);
                    }
                }
            }
            if (Shafts != null)
            {
                for (int i = 0; i < activeShaftCount; i++)
                {
                    float phase = now * (0.13f + i * 0.035f) + i * 1.71f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(phase);
                    Shafts[i].anchoredPosition = shaftOrigins[i] + new Vector2(
                        Mathf.Sin(phase * 0.61f) * 10f,
                        Mathf.Sin(phase * 0.43f) * 7f) * motion;
                    Shafts[i].localScale = Vector3.Scale(
                        shaftBaseScale[i],
                        new Vector3(1f + pulse * 0.035f * motion, 1f + pulse * 0.018f * motion, 1f));
                    if (ShaftGroups[i] != null)
                    {
                        ShaftGroups[i].alpha = shaftBaseAlpha[i] * (0.68f + pulse * 0.32f);
                    }
                }
            }
        }
    }

    public sealed class ButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public RectTransform Target;
        public Image HoverRail;
        public Vector2 HoverOffset = Vector2.zero;
        public float HoverScale = 1.045f;
        public float HoverAngle = 0f;
        private Vector3 baseScale = Vector3.one;
        private Vector2 basePosition;
        private Vector3 baseEuler;
        private float targetScale = 1f;
        private float currentScale = 1f;
        private float targetAngle = 0f;
        private float currentAngle = 0f;
        private Vector2 targetOffset = Vector2.zero;
        private Vector2 currentOffset = Vector2.zero;
        private float targetRailAlpha = 0.22f;
        private float scaleVelocity;
        private float angleVelocity;
        private Vector2 offsetVelocity;
        private float railVelocity;
        private bool baseCaptured;
        private bool usesLift;
        private int restingSiblingIndex = -1;
        private bool animating;
        private static float lastHoverSoundAt;

        public void ConfigureHover(Vector2 offset, float scale, float angle)
        {
            HoverOffset = offset;
            HoverScale = scale;
            HoverAngle = angle;
            CaptureBase();
        }

        private void CaptureBase()
        {
            if (Target == null || baseCaptured)
            {
                return;
            }
            baseScale = Target.localScale;
            basePosition = Target.anchoredPosition;
            baseEuler = Target.localEulerAngles;
            baseCaptured = true;
        }

        private void Update()
        {
            if (Target == null)
            {
                return;
            }
            if (!baseCaptured)
            {
                CaptureBase();
            }
            if (!animating)
            {
                return;
            }
            float dt = Mathf.Min(0.08f, Time.unscaledDeltaTime);
            float response = Mathf.Lerp(0.10f, 0.058f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            targetScale = Mathf.Max(0.2f, targetScale);
            currentScale = Mathf.SmoothDamp(currentScale, targetScale, ref scaleVelocity, response, Mathf.Infinity, dt);
            currentOffset.x = Mathf.SmoothDamp(currentOffset.x, targetOffset.x, ref offsetVelocity.x, response, Mathf.Infinity, dt);
            currentOffset.y = Mathf.SmoothDamp(currentOffset.y, targetOffset.y, ref offsetVelocity.y, response + 0.015f, Mathf.Infinity, dt);
            currentAngle = Mathf.SmoothDampAngle(currentAngle, targetAngle, ref angleVelocity, response + 0.025f, Mathf.Infinity, dt);
            Target.localScale = baseScale * Mathf.Lerp(1f, currentScale, Mathf.Lerp(0.62f, 1f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale)));
            Target.anchoredPosition = basePosition + currentOffset * Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            Target.localEulerAngles = baseEuler + new Vector3(0f, 0f, currentAngle * Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale)));
            if (HoverRail != null)
            {
                Color rail = HoverRail.color;
                rail.a = Mathf.SmoothDamp(rail.a, targetRailAlpha, ref railVelocity, 0.085f, Mathf.Infinity, dt);
                HoverRail.color = rail;
            }

            bool settled =
                Mathf.Abs(currentScale - targetScale) < 0.0008f &&
                offsetVelocity.sqrMagnitude < 0.04f &&
                Mathf.Abs(currentAngle - targetAngle) < 0.02f &&
                Mathf.Abs(angleVelocity) < 0.08f &&
                (HoverRail == null || Mathf.Abs(HoverRail.color.a - targetRailAlpha) < 0.003f);
            if (!settled)
            {
                return;
            }

            currentScale = targetScale;
            currentOffset = targetOffset;
            currentAngle = targetAngle;
            scaleVelocity = 0f;
            offsetVelocity = Vector2.zero;
            angleVelocity = 0f;
            railVelocity = 0f;
            float strength = Mathf.Lerp(0.62f, 1f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            Target.localScale = baseScale * Mathf.Lerp(1f, currentScale, strength);
            Target.anchoredPosition = basePosition + currentOffset * Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            Target.localEulerAngles = baseEuler + new Vector3(0f, 0f, currentAngle * Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale)));
            if (HoverRail != null)
            {
                Color rail = HoverRail.color;
                rail.a = targetRailAlpha;
                HoverRail.color = rail;
            }
            animating = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Target == null)
            {
                return;
            }
            CaptureBase();
            targetScale = HoverScale;
            targetRailAlpha = 1f;
            targetOffset = HoverOffset;
            targetAngle = HoverAngle;
            animating = true;
            if (Time.unscaledTime - lastHoverSoundAt > 0.05f)
            {
                lastHoverSoundAt = Time.unscaledTime;
                UiAudioBus.Play(UiSoundCue.Hover, 0.22f);
            }
            usesLift = HoverOffset.sqrMagnitude > 0.01f;
            if (usesLift && restingSiblingIndex < 0)
            {
                restingSiblingIndex = Target.GetSiblingIndex();
                Target.SetAsLastSibling();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            targetScale = 1f;
            targetRailAlpha = 0.22f;
            targetOffset = Vector2.zero;
            targetAngle = 0f;
            animating = true;
            if (usesLift && restingSiblingIndex >= 0)
            {
                Target.SetSiblingIndex(Mathf.Min(restingSiblingIndex, Target.parent.childCount - 1));
                restingSiblingIndex = -1;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            targetScale = HoverScale * 0.955f;
            targetRailAlpha = 0.7f;
            targetOffset = HoverOffset + new Vector2(0f, -2.5f);
            animating = true;
            UiAudioBus.Play(UiSoundCue.Click, 0.26f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            targetScale = HoverScale;
            targetRailAlpha = 1f;
            targetOffset = HoverOffset;
            animating = true;
        }

        public Vector2 BasePosition
        {
            get
            {
                if (!baseCaptured)
                {
                    CaptureBase();
                }
                return basePosition;
            }
        }

        public Vector3 BaseScale
        {
            get
            {
                if (!baseCaptured)
                {
                    CaptureBase();
                }
                return baseScale;
            }
        }

        public Vector3 BaseEuler
        {
            get
            {
                if (!baseCaptured)
                {
                    CaptureBase();
                }
                return baseEuler;
            }
        }

        public void ReleaseVisualState()
        {
            targetScale = 1f;
            targetOffset = Vector2.zero;
            targetAngle = 0f;
            currentScale = 1f;
            currentOffset = Vector2.zero;
            currentAngle = 0f;
            scaleVelocity = 0f;
            angleVelocity = 0f;
            offsetVelocity = Vector2.zero;
            railVelocity = 0f;
            animating = false;
            if (Target != null && baseCaptured)
            {
                Target.localScale = baseScale;
                Target.anchoredPosition = basePosition;
                Target.localEulerAngles = baseEuler;
            }
            restingSiblingIndex = -1;
        }
    }

    public sealed class ToggleButtonVisual : MonoBehaviour
    {
        private string baseLabel = "";
        private Text label;
        private Image frame;
        private Image fill;
        private Image hoverRail;
        private ButtonMotion motion;
        private RectTransform buttonRect;
        private Vector3 buttonBaseScale = Vector3.one;
        private float selectionPulse;
        private bool selected;

        public void Configure(string value, Button button)
        {
            baseLabel = value;
            label = button.GetComponentInChildren<Text>();
            fill = button.targetGraphic as Image;
            frame = button.transform.parent.GetComponent<Image>();
            motion = transform.parent.GetComponent<ButtonMotion>();
            hoverRail = motion == null ? null : motion.HoverRail;
            buttonRect = (RectTransform)button.transform;
            buttonBaseScale = buttonRect.localScale;
            selected = true;
        }

        public void SetSelected(bool value)
        {
            if (selected == value && label != null &&
                label.text == (value ? baseLabel + "  ✓" : baseLabel))
            {
                return;
            }
            selected = value;
            selectionPulse = value ? 1f : 0f;
            Color fillColor = value ? UiFactory.Crimson : UiFactory.White;
            Color textColor = value ? UiFactory.White : UiFactory.Ink;
            if (fill != null)
            {
                fill.color = fillColor;
            }
            if (frame != null)
            {
                frame.color = value ? UiFactory.Ink : UiFactory.WithAlpha(UiFactory.Ink, 0.42f);
            }
            if (label != null)
            {
                label.text = value ? baseLabel + "  ✓" : baseLabel;
                label.color = textColor;
            }
            if (hoverRail != null)
            {
                hoverRail.color = UiFactory.WithAlpha(textColor, value ? 0.9f : 0.22f);
            }
        }

        private void Update()
        {
            if (buttonRect == null || selectionPulse <= 0f)
            {
                return;
            }
            selectionPulse = Mathf.MoveTowards(selectionPulse, 0f, Mathf.Min(0.08f, Time.unscaledDeltaTime) / UiSettings.Pace(0.22f));
            float pop = Mathf.Sin((1f - selectionPulse) * Mathf.PI) * 0.055f;
            buttonRect.localScale = buttonBaseScale * (1f + pop);
            if (selectionPulse <= 0f)
            {
                buttonRect.localScale = buttonBaseScale;
            }
        }
    }

    public sealed class SpeechBubbleGraphic : MaskableGraphic
    {
        public Color FillColor = Color.white;
        public Color OutlineColor = Color.black;
        public float BorderWidth = 4f;
        public float BodyOffset = 96f;
        public float CornerRadius = 18f;
        public float TailTipX = 40f;
        public float TailTipY = 322f;
        public float TailWidth = 64f;

        public void Configure(Color fill, Color outline, float borderWidth, float bodyOffset, float cornerRadius)
        {
            FillColor = fill;
            OutlineColor = outline;
            BorderWidth = borderWidth;
            BodyOffset = bodyOffset;
            CornerRadius = cornerRadius;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            float width = rect.width;
            float height = rect.height;
            if (width <= 1f || height <= 1f)
            {
                return;
            }

            float left = Mathf.Clamp(BodyOffset, 0f, width - 2f);
            float radius = Mathf.Clamp(CornerRadius, 4f, Mathf.Min((width - left) * 0.18f, height * 0.16f));
            const int segments = 6;
            List<Vector2> body = new List<Vector2>(segments * 4 + 4);

            AddRoundedBody(body, left, width, height, radius, segments);

            Vector2 center = new Vector2((left + width) * 0.5f, height * 0.5f);
            int centerIndex = vh.currentVertCount;
            vh.AddVert(ToUiPoint(rect, center), FillColor, Vector2.zero);
            int firstBodyIndex = vh.currentVertCount;
            for (int i = 0; i < body.Count; i++)
            {
                vh.AddVert(ToUiPoint(rect, body[i]), FillColor, Vector2.zero);
            }
            for (int i = 0; i < body.Count; i++)
            {
                int next = (i + 1) % body.Count;
                vh.AddTriangle(centerIndex, firstBodyIndex + i, firstBodyIndex + next);
            }

            float safeTailWidth = Mathf.Clamp(TailWidth, 34f, Mathf.Max(34f, height - radius * 2f - 16f));
            float tailBottom = Mathf.Min(TailTipY - 18f, height - radius);
            float tailTop = tailBottom - safeTailWidth;
            tailBottom = Mathf.Max(tailTop + 24f, tailBottom);
            Vector2 tailTopPoint = new Vector2(left, tailTop);
            Vector2 tailTipPoint = new Vector2(Mathf.Clamp(TailTipX, 2f, left - 20f), TailTipY);
            Vector2 tailBottomPoint = new Vector2(left, tailBottom);
            int tailIndex = vh.currentVertCount;
            vh.AddVert(ToUiPoint(rect, tailTopPoint), FillColor, Vector2.zero);
            vh.AddVert(ToUiPoint(rect, tailTipPoint), FillColor, Vector2.zero);
            vh.AddVert(ToUiPoint(rect, tailBottomPoint), FillColor, Vector2.zero);
            vh.AddTriangle(tailIndex, tailIndex + 1, tailIndex + 2);

            if (BorderWidth <= 0.01f)
            {
                return;
            }

            List<Vector2> outline = new List<Vector2>(body.Count + 8);
            AddRoundedBody(outline, left, width, height, radius, segments);
            outline.Add(tailBottomPoint);
            outline.Add(tailTipPoint);
            outline.Add(tailTopPoint);

            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = ToUiPoint(rect, outline[i]);
                Vector2 b = ToUiPoint(rect, outline[(i + 1) % outline.Count]);
                AddStrokeSegment(vh, a, b, BorderWidth, OutlineColor);
                AddStrokeJoint(vh, a, BorderWidth * 0.5f, OutlineColor);
            }
        }

        private static void AddRoundedBody(List<Vector2> points, float left, float right, float height, float radius, int segments)
        {
            AddArc(points, left + radius, radius, radius, Mathf.PI, Mathf.PI * 1.5f, segments);
            AddArc(points, right - radius, radius, radius, -Mathf.PI * 0.5f, 0f, segments);
            AddArc(points, right - radius, height - radius, radius, 0f, Mathf.PI * 0.5f, segments);
            AddArc(points, left + radius, height - radius, radius, Mathf.PI * 0.5f, Mathf.PI, segments);
        }

        private static void AddArc(List<Vector2> points, float cx, float cy, float radius, float start, float end, int segments)
        {
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Lerp(start, end, i / (float)segments);
                points.Add(new Vector2(cx + Mathf.Cos(angle) * radius, cy + Mathf.Sin(angle) * radius));
            }
        }

        private static Vector2 ToUiPoint(Rect rect, Vector2 topOriginPoint)
        {
            return new Vector2(rect.xMin + topOriginPoint.x, rect.yMax - topOriginPoint.y);
        }

        private static void AddStrokeSegment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 delta = b - a;
            if (delta.sqrMagnitude < 0.001f)
            {
                return;
            }
            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (width * 0.5f);
            int index = vh.currentVertCount;
            vh.AddVert(a - normal, color, Vector2.zero);
            vh.AddVert(a + normal, color, Vector2.zero);
            vh.AddVert(b + normal, color, Vector2.zero);
            vh.AddVert(b - normal, color, Vector2.zero);
            vh.AddTriangle(index, index + 1, index + 2);
            vh.AddTriangle(index, index + 2, index + 3);
        }

        private static void AddStrokeJoint(VertexHelper vh, Vector2 center, float radius, Color color)
        {
            const int segments = 8;
            int centerIndex = vh.currentVertCount;
            vh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
            }
            for (int i = 0; i < segments; i++)
            {
                vh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 1 + ((i + 1) % segments));
            }
        }
    }

    public sealed class HoverPreviewRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Action BuildContent;
        public RectTransform PreviewRoot;
        public CanvasGroup PreviewGroup;
        private bool hiddenByDrag;
        private bool pointerInside;
        private Vector2 basePosition;
        private Vector3 baseScale = Vector3.one;
        private Vector3 baseEuler;
        private float progress;
        private float targetProgress;
        private bool captured;

        private void Awake()
        {
            CaptureRest();
        }

        private void CaptureRest()
        {
            if (captured || PreviewRoot == null)
            {
                return;
            }
            basePosition = PreviewRoot.anchoredPosition;
            baseScale = PreviewRoot.localScale;
            baseEuler = PreviewRoot.localEulerAngles;
            captured = true;
        }

        public void HideForDrag()
        {
            hiddenByDrag = true;
            targetProgress = 0f;
            progress = 0f;
            if (PreviewGroup != null)
            {
                PreviewGroup.alpha = 0f;
            }
            ApplyPreview(0f);
        }

        public void ResumeAfterDrag()
        {
            hiddenByDrag = false;
            if (!pointerInside || !UiSettings.HoverInspectEnabled || PreviewRoot == null || PreviewGroup == null)
            {
                return;
            }
            ShowInspect();
        }

        private void ShowInspect()
        {
            if (BuildContent != null)
            {
                BuildContent();
                BuildContent = null;
            }
            CaptureRest();
            PreviewRoot.SetAsLastSibling();
            targetProgress = 1f;
            progress = Mathf.Max(progress, 0.12f);
            ApplyPreview(progress);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            pointerInside = true;
            if (!UiSettings.HoverInspectEnabled || hiddenByDrag || PreviewRoot == null || PreviewGroup == null)
            {
                return;
            }
            ShowInspect();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pointerInside = true;
            if (!UiSettings.HoverInspectEnabled || hiddenByDrag || PreviewRoot == null || PreviewGroup == null)
            {
                return;
            }
            ShowInspect();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pointerInside = false;
            hiddenByDrag = false;
            targetProgress = 0f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pointerInside = false;
            hiddenByDrag = false;
            targetProgress = 0f;
        }

        private void Update()
        {
            if (PreviewGroup == null || PreviewRoot == null)
            {
                return;
            }
            if (progress == targetProgress)
            {
                return;
            }
            if (Mathf.Abs(progress - targetProgress) < 0.0005f)
            {
                progress = targetProgress;
                ApplyPreview(progress);
                return;
            }
            float dt = Mathf.Min(0.08f, Time.unscaledDeltaTime);
            float duration = targetProgress > progress ? 0.14f : 0.10f;
            progress = Mathf.MoveTowards(progress, targetProgress, dt / UiSettings.Pace(duration));
            ApplyPreview(progress);
        }

        private void ApplyPreview(float value)
        {
            if (!captured || PreviewRoot == null)
            {
                return;
            }
            float t = Mathf.Clamp01(value);
            float eased = 1f - Mathf.Pow(1f - t, 4f);
            float motion = Mathf.Lerp(0.68f, 1.08f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            float pop = Mathf.Sin(t * Mathf.PI) * 0.024f * motion;
            if (PreviewGroup != null)
            {
                PreviewGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.45f));
            }
            PreviewRoot.anchoredPosition = basePosition + new Vector2(0f, -20f * (1f - eased) * motion);
            PreviewRoot.localScale = baseScale * (Mathf.Lerp(0.925f, 1f, eased) + pop);
            PreviewRoot.localEulerAngles = baseEuler + new Vector3(0f, 0f, -1.8f * (1f - eased) * motion);
        }

        private void OnDisable()
        {
            progress = 0f;
            targetProgress = 0f;
            if (PreviewGroup != null)
            {
                PreviewGroup.alpha = 0f;
            }
            ApplyPreview(0f);
        }
    }

    public sealed class BattleCardDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RectTransform Target;
        public RectTransform DragSurface;
        public ButtonMotion Motion;
        public Graphic ReadyOutline;
        public Graphic ReleaseLine;
        public Text HintLabel;
        public CanvasGroup InspectGroup;
        public UnityAction Commit;
        public Func<bool> CanCommit;
        public float ReleaseThreshold = 92f;
        public float MaxUpwardTravel = 210f;
        public int HomeSiblingIndex = -1;

        private const float ReturnDuration = 0.24f;
        private const int GhostCapacity = 4;
        private CanvasGroup group;
        private bool dragging;
        private bool returning;
        private bool ready;
        private bool wasReady;
        private Vector2 startPointer;
        private Vector2 startPosition;
        private Vector3 startScale;
        private Vector3 startEuler;
        private Vector2 returnStartPosition;
        private Vector3 returnStartScale;
        private Vector3 returnStartEuler;
        private float returnStartAlpha;
        private float returnElapsed;
        private Color outlineBaseColor = Color.white;
        private Color lineBaseColor = Color.white;
        private Color hintBaseColor = Color.white;
        private string restingHint = "";
        private RectTransform[] ghostRects;
        private CanvasGroup[] ghostGroups;
        private Vector2[] ghostVelocities;
        private Vector3[] ghostStartScales;
        private float[] ghostAngles;
        private float[] ghostLives;
        private float[] ghostLifetime;
        private int ghostCursor;
        private float ghostClock;
        private Vector2 lastDragSample;
        private Vector2 lastDragDelta;
        private bool hasDragSample;
        private float readyPulse;
        private float grabPulse;
        private float lastFeedbackProgress;
        private int activeGhostCount;

        public void Configure(
            RectTransform target,
            RectTransform dragSurface,
            ButtonMotion motion,
            Graphic readyOutline,
            Graphic releaseLine,
            Text hintLabel,
            UnityAction commit,
            Func<bool> canCommit,
            int homeSiblingIndex)
        {
            Target = target;
            DragSurface = dragSurface;
            Motion = motion;
            ReadyOutline = readyOutline;
            ReleaseLine = releaseLine;
            HintLabel = hintLabel;
            Commit = commit;
            CanCommit = canCommit;
            HomeSiblingIndex = homeSiblingIndex;
            EnsureGroup();
        }

        private void Awake()
        {
            EnsureGroup();
        }

        private void EnsureGroup()
        {
            if (Target == null)
            {
                return;
            }
            if (group == null)
            {
                group = Target.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    group = Target.gameObject.AddComponent<CanvasGroup>();
                }
            }
        }

        private void BuildGhosts()
        {
            if (ghostRects != null || Target == null || DragSurface == null)
            {
                return;
            }
            ghostRects = new RectTransform[GhostCapacity];
            ghostGroups = new CanvasGroup[GhostCapacity];
            ghostVelocities = new Vector2[GhostCapacity];
            ghostStartScales = new Vector3[GhostCapacity];
            ghostAngles = new float[GhostCapacity];
            ghostLives = new float[GhostCapacity];
            ghostLifetime = new float[GhostCapacity];
            for (int i = 0; i < GhostCapacity; i++)
            {
                Color accent = i % 2 == 0 ? UiFactory.Amber : UiFactory.Ice;
                RectTransform fill = UiFactory.CutPanel(
                    DragSurface,
                    "DragAfterimage" + i,
                    0f,
                    0f,
                    Mathf.Max(80f, Target.rect.width - 4f),
                    Mathf.Max(80f, Target.rect.height - 4f),
                    UiFactory.WithAlpha(accent, 0.045f),
                    UiFactory.WithAlpha(accent, 0.55f),
                    2f,
                    false,
                    0f,
                    14);
                RectTransform root = (RectTransform)fill.parent;
                root.anchorMin = Target.anchorMin;
                root.anchorMax = Target.anchorMax;
                root.pivot = Target.pivot;
                root.anchoredPosition = Target.anchoredPosition;
                root.localScale = Target.localScale;
                root.localEulerAngles = Target.localEulerAngles;
                CanvasGroup ghostGroup = root.gameObject.AddComponent<CanvasGroup>();
                ghostGroup.alpha = 0f;
                ghostGroup.interactable = false;
                ghostGroup.blocksRaycasts = false;
                ghostRects[i] = root;
                ghostGroups[i] = ghostGroup;
                ghostLives[i] = 0f;
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (dragging || returning || Target == null || DragSurface == null)
            {
                return;
            }
            if (CanCommit != null && !CanCommit())
            {
                return;
            }

            EnsureGroup();
            if (Motion != null)
            {
                Motion.enabled = false;
            }
            if (InspectGroup != null)
            {
                InspectGroup.alpha = 0f;
            }
            HoverPreviewRelay previewRelay = Target.GetComponent<HoverPreviewRelay>();
            if (previewRelay != null)
            {
                previewRelay.HideForDrag();
            }
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            BuildGhosts();
            Target.SetAsLastSibling();
            if (ghostRects != null)
            {
                for (int i = 0; i < ghostRects.Length; i++)
                {
                    ghostRects[i].SetSiblingIndex(Target.GetSiblingIndex());
                    ghostGroups[i].alpha = 0f;
                    ghostLives[i] = 0f;
                }
            }
            activeGhostCount = 0;

            startPointer = PointerToSurface(eventData, true);
            startPosition = Target.anchoredPosition;
            startScale = Target.localScale;
            startEuler = Target.localEulerAngles;
            if (ReadyOutline != null)
            {
                outlineBaseColor = ReadyOutline.color;
            }
            if (ReleaseLine != null)
            {
                lineBaseColor = ReleaseLine.color;
            }
            if (HintLabel != null)
            {
                hintBaseColor = HintLabel.color;
                restingHint = HintLabel.text;
            }

            dragging = true;
            returning = false;
            ready = false;
            wasReady = false;
            readyPulse = 0f;
            ghostClock = 0f;
            hasDragSample = false;
            lastDragDelta = Vector2.zero;
            grabPulse = 1f;
            UiAudioBus.Play(UiSoundCue.CardGrab, 0.46f);
            ApplyFeedback(0f);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }
            if (Target == null)
            {
                dragging = false;
                return;
            }
            if (CanCommit != null && !CanCommit())
            {
                BeginReturn();
                return;
            }

            Vector2 delta = PointerToSurface(eventData) - startPointer;
            delta.x = Mathf.Clamp(delta.x, -72f, 72f);
            delta.y = Mathf.Clamp(delta.y, -34f, MaxUpwardTravel);
            lastDragDelta = delta;
            Target.anchoredPosition = startPosition + delta;

            float progress = Mathf.Clamp01(delta.y / Mathf.Max(1f, ReleaseThreshold));
            lastFeedbackProgress = progress;
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            ready = delta.y >= ReleaseThreshold;
            if (ready && !wasReady)
            {
                readyPulse = 1f;
                UiAudioBus.Play(UiSoundCue.CardReady, 0.52f);
            }
            wasReady = ready;
            ApplyDragPose(progress, eased);
            ApplyFeedback(progress);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }
            ready = PointerToSurface(eventData).y - startPointer.y >= ReleaseThreshold;
            dragging = false;
            bool allowed = CanCommit == null || CanCommit();
            if (ready && allowed && Commit != null)
            {
                UiAudioBus.Play(UiSoundCue.CardRelease, 0.58f);
                if (group != null)
                {
                    group.interactable = false;
                    group.blocksRaycasts = false;
                }
                Commit.Invoke();
                return;
            }
            UiAudioBus.Play(UiSoundCue.CardReturn, 0.35f);
            BeginReturn();
        }

        private Vector2 PointerToSurface(PointerEventData eventData, bool origin = false)
        {
            Vector2 point;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                DragSurface,
                origin ? eventData.pressPosition : eventData.position,
                eventData.pressEventCamera,
                out point);
            return point;
        }

        private void ApplyFeedback(float progress)
        {
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
            Color readyColor = Color.Lerp(UiFactory.Amber, UiFactory.White, readyPulse * 0.72f);
            if (ReadyOutline != null)
            {
                ReadyOutline.color = Color.Lerp(outlineBaseColor, readyColor, eased);
            }
            if (ReleaseLine != null)
            {
                Color pulseColor = Color.Lerp(lineBaseColor, readyColor, eased);
                pulseColor.a = Mathf.Clamp01(lineBaseColor.a + eased * 0.64f + readyPulse * 0.24f);
                ReleaseLine.color = pulseColor;
            }
            if (HintLabel != null)
            {
                HintLabel.color = Color.Lerp(hintBaseColor, UiFactory.Ink, eased);
                HintLabel.text = ready ? "已越过出牌线  ·  松手打出" : restingHint;
            }
        }

        private void ApplyDragPose(float progress, float eased)
        {
            if (Target == null)
            {
                return;
            }
            float motion = Mathf.Lerp(0.72f, 1.08f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            float horizontalTilt = Mathf.Clamp(lastDragDelta.x / 72f, -1f, 1f) * 4.8f;
            float progressLean = Mathf.LerpAngle(
                startEuler.z,
                horizontalTilt - Mathf.Clamp01(progress) * 1.1f,
                eased);
            float readyPop = Mathf.Sin((1f - Mathf.Clamp01(readyPulse)) * Mathf.PI) * 0.03f * motion;
            float grabCompression = Mathf.Clamp01(grabPulse) * 0.022f * motion;
            float scale = Mathf.LerpUnclamped(startScale.x, 1.07f, eased) - grabCompression + readyPop;
            Target.localScale = startScale * (scale / Mathf.Max(0.001f, startScale.x));
            Target.localEulerAngles = new Vector3(0f, 0f, progressLean);
        }

        private void BeginReturn()
        {
            if (Target == null)
            {
                dragging = false;
                returning = false;
                return;
            }
            dragging = false;
            ready = false;
            returning = true;
            returnElapsed = 0f;
            returnStartPosition = Target.anchoredPosition;
            returnStartScale = Target.localScale;
            returnStartEuler = Target.localEulerAngles;
            returnStartAlpha = group != null ? group.alpha : 1f;
            if (HintLabel != null)
            {
                HintLabel.text = restingHint;
            }
            if (ReleaseLine != null)
            {
                ReleaseLine.color = lineBaseColor;
            }
        }

        private void Update()
        {
            if (!dragging && !returning && activeGhostCount <= 0)
            {
                return;
            }
            float dt = Mathf.Min(0.08f, Time.unscaledDeltaTime);
            AnimateGhosts(dt);
            if (dragging)
            {
                grabPulse = Mathf.MoveTowards(grabPulse, 0f, dt * 6.5f);
                ghostClock -= dt;
                if (ghostClock <= 0f)
                {
                    SpawnGhost();
                    ghostClock = UiSettings.PerformanceTier <= 0 ? 0.09f : Mathf.Lerp(0.052f, 0.032f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
                }
                if (readyPulse > 0f)
                {
                    readyPulse = Mathf.MoveTowards(readyPulse, 0f, dt * 4.3f);
                }
                if (readyPulse > 0f || grabPulse > 0f)
                {
                    float feedbackEase = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(lastFeedbackProgress));
                    ApplyDragPose(lastFeedbackProgress, feedbackEase);
                    ApplyFeedback(lastFeedbackProgress);
                }
            }
            if (!returning || Target == null)
            {
                return;
            }
            returnElapsed += dt;
            float t = Mathf.Clamp01(returnElapsed / UiSettings.Pace(ReturnDuration));
            float eased = Spring01(t);
            Vector2 homePosition = Motion != null ? Motion.BasePosition : startPosition;
            Vector3 homeScale = Motion != null ? Motion.BaseScale : Vector3.one;
            Vector3 homeEuler = Motion != null ? Motion.BaseEuler : startEuler;

            Target.anchoredPosition = Vector2.LerpUnclamped(returnStartPosition, homePosition, eased);
            Target.localScale = Vector3.LerpUnclamped(returnStartScale, homeScale, eased);
            float angle = Mathf.LerpAngle(returnStartEuler.z, homeEuler.z, eased);
            Target.localEulerAngles = new Vector3(0f, 0f, angle);
            if (ReadyOutline != null)
            {
                ReadyOutline.color = outlineBaseColor;
            }
            if (HintLabel != null)
            {
                HintLabel.color = hintBaseColor;
            }
            if (group != null)
            {
                group.alpha = Mathf.Lerp(returnStartAlpha, 1f, eased);
            }

            if (t < 1f)
            {
                return;
            }
            returning = false;
            if (group != null)
            {
                group.alpha = 1f;
                group.interactable = true;
                group.blocksRaycasts = true;
            }
            if (Motion != null)
            {
                Motion.enabled = true;
                Motion.ReleaseVisualState();
            }
            if (HomeSiblingIndex >= 0 && Target.parent != null)
            {
                Target.SetSiblingIndex(Mathf.Clamp(HomeSiblingIndex, 0, Target.parent.childCount - 1));
            }
            HoverPreviewRelay previewRelay = Target.GetComponent<HoverPreviewRelay>();
            if (previewRelay != null)
            {
                previewRelay.ResumeAfterDrag();
            }
        }

        private void SpawnGhost()
        {
            if (Target == null || ghostRects == null)
            {
                return;
            }
            int activeCapacity = UiSettings.PerformanceTier <= 0 ? 2 : GhostCapacity;
            int index = ghostCursor++ % activeCapacity;
            if (ghostLives[index] <= 0f)
            {
                activeGhostCount += 1;
            }
            Vector2 velocity = hasDragSample
                ? Vector2.ClampMagnitude((Target.anchoredPosition - lastDragSample) * 1.8f, 110f)
                : Vector2.zero;
            lastDragSample = Target.anchoredPosition;
            hasDragSample = true;
            ghostRects[index].anchoredPosition = Target.anchoredPosition;
            ghostRects[index].localScale = Target.localScale;
            ghostStartScales[index] = Target.localScale;
            ghostAngles[index] = Target.localEulerAngles.z;
            ghostRects[index].localEulerAngles = new Vector3(0f, 0f, ghostAngles[index]);
            ghostVelocities[index] = velocity;
            ghostLifetime[index] = Mathf.Lerp(0.18f, 0.13f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            ghostLives[index] = ghostLifetime[index];
            ghostGroups[index].alpha = 0.36f;
        }

        private void AnimateGhosts(float dt)
        {
            if (ghostRects == null)
            {
                return;
            }
            for (int i = 0; i < ghostRects.Length; i++)
            {
                if (ghostLives[i] <= 0f)
                {
                    continue;
                }
                ghostLives[i] -= dt;
                if (ghostLives[i] <= 0f)
                {
                    ghostGroups[i].alpha = 0f;
                    activeGhostCount = Mathf.Max(0, activeGhostCount - 1);
                    continue;
                }
                float lifetime = Mathf.Max(0.01f, ghostLifetime[i]);
                float normalized = 1f - ghostLives[i] / lifetime;
                float remaining = Mathf.Clamp01(ghostLives[i] / lifetime);
                ghostRects[i].anchoredPosition += ghostVelocities[i] * dt;
                ghostVelocities[i] *= Mathf.Exp(-4.5f * dt);
                ghostRects[i].localScale = ghostStartScales[i] * Mathf.Lerp(1f, 0.965f, normalized);
                ghostGroups[i].alpha = 0.36f * remaining * remaining;
            }
        }

        private static float Spring01(float value)
        {
            float t = Mathf.Clamp01(value);
            if (t >= 1f)
            {
                return 1f;
            }
            float omega = 11.5f;
            float damping = 6.8f;
            return 1f - Mathf.Exp(-damping * t) * (Mathf.Cos(omega * t) + (damping / omega) * Mathf.Sin(omega * t));
        }
    }

    public sealed class UiReveal : MonoBehaviour
    {
        public float Delay;
        public float Duration = 0.28f;
        public Vector2 Offset = new Vector2(0f, 20f);
        public float ScaleFrom = 0.982f;
        private RectTransform rect;
        private CanvasGroup group;
        private Vector2 destination;
        private Vector3 baseScale = Vector3.one;
        private Vector3 baseEuler;
        private float elapsed;

        private void Awake()
        {
            rect = (RectTransform)transform;
            destination = rect.anchoredPosition;
            baseScale = rect.localScale;
            baseEuler = rect.localEulerAngles;
            rect.anchoredPosition = destination + Offset;
            group = gameObject.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = 0f;
            rect.localScale = baseScale * ScaleFrom;
        }

        private void Update()
        {
            elapsed += Mathf.Min(0.1f, Time.unscaledDeltaTime);
            float t = Mathf.Clamp01((elapsed - Delay) / Mathf.Max(0.01f, UiSettings.Pace(Duration)));
            float eased = 1f - Mathf.Pow(1f - t, 4f);
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.24f));
            float motion = Mathf.Lerp(0.62f, 1.04f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            group.alpha = fade;
            float drift = Mathf.Sin(t * Mathf.PI) * 0.045f * motion;
            rect.anchoredPosition = Vector2.LerpUnclamped(
                destination + Offset * motion,
                destination,
                Mathf.Clamp01(eased + drift));
            float scaleEase = 1f - Mathf.Pow(1f - t, 3f);
            rect.localScale = baseScale * Mathf.LerpUnclamped(ScaleFrom, 1f, scaleEase);
            if (t >= 1f)
            {
                group.alpha = 1f;
                rect.anchoredPosition = destination;
                rect.localScale = baseScale;
                rect.localEulerAngles = baseEuler;
                Destroy(this);
            }
        }
    }

    public sealed class UiFadeIn : MonoBehaviour
    {
        private CanvasGroup group;
        private float duration;
        private float elapsed;

        public void Bind(CanvasGroup target, float seconds)
        {
            group = target;
            duration = Mathf.Max(0.01f, UiSettings.Pace(seconds));
            elapsed = 0f;
            if (group != null)
            {
                group.alpha = 0f;
            }
        }

        private void Update()
        {
            if (group == null)
            {
                Destroy(this);
                return;
            }
            elapsed += Mathf.Min(0.1f, Time.unscaledDeltaTime);
            float t = Mathf.Clamp01(elapsed / duration);
            group.alpha = Mathf.SmoothStep(0f, 1f, t);
            if (t >= 1f)
            {
                group.alpha = 1f;
                Destroy(this);
            }
        }
    }

    public sealed class UiExitMotion : MonoBehaviour
    {
        private CanvasGroup group;
        private RectTransform rect;
        private float duration = 0.15f;
        private float elapsed;
        private Vector3 baseScale = Vector3.one;
        private bool active;

        public void Begin(float seconds)
        {
            group = gameObject.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }
            rect = transform as RectTransform;
            baseScale = rect != null ? rect.localScale : Vector3.one;
            duration = Mathf.Max(0.01f, UiSettings.Pace(seconds));
            elapsed = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            active = true;
        }

        private void Update()
        {
            if (!active)
            {
                return;
            }
            elapsed += Mathf.Min(0.1f, Time.unscaledDeltaTime);
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            if (group != null)
            {
                group.alpha = 1f - eased;
            }
            if (rect != null)
            {
                rect.localScale = baseScale * Mathf.Lerp(1f, 0.992f, eased * 0.22f);
            }
            if (t >= 1f)
            {
                active = false;
                Destroy(gameObject);
            }
        }
    }

    public sealed class TitleHeroMotion : MonoBehaviour
    {
        private RectTransform art;
        private CanvasGroup group;
        private Vector2 basePosition;
        private Vector3 baseScale = Vector3.one;
        private float elapsed;
        private const float IntroDuration = 0.76f;

        public void Bind(RectTransform artRect, CanvasGroup canvasGroup)
        {
            art = artRect;
            group = canvasGroup;
            basePosition = art.anchoredPosition;
            baseScale = art.localScale;
            elapsed = 0f;
            art.localScale = baseScale * 1.045f;
            group.alpha = 0f;
        }

        private void Update()
        {
            if (art == null || group == null)
            {
                return;
            }
            float dt = Mathf.Min(0.08f, Time.unscaledDeltaTime);
            elapsed += dt;
            float introDuration = UiSettings.Pace(IntroDuration);
            if (elapsed <= introDuration)
            {
                float t = Mathf.Clamp01(elapsed / introDuration);
                float eased = Spring01(t);
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.25f));
                group.alpha = alpha;
                float settle = 1f - eased;
                art.localScale = baseScale * Mathf.Lerp(1f, 1.045f, settle);
                art.anchoredPosition = basePosition + new Vector2(0f, -7f * settle);
                if (t >= 1f)
                {
                    group.alpha = 1f;
                    art.localScale = baseScale;
                    art.anchoredPosition = basePosition;
                }
                return;
            }

            float now = Time.unscaledTime;
            float motion = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            float phase = now * 0.42f;
            float motionMask = UiSettings.PerformanceTier <= 0 ? 0.45f : 1f;
            group.alpha = 1f;
            art.localScale = baseScale * (1f + Mathf.Sin(phase * 0.73f) * 0.0032f * motion * motionMask);
            art.anchoredPosition = basePosition + new Vector2(
                Mathf.Sin(phase) * 3.2f,
                Mathf.Sin(phase * 0.71f + 0.8f) * 1.8f) * motion * motionMask;
        }

        private static float Spring01(float value)
        {
            float t = Mathf.Clamp01(value);
            if (t >= 1f)
            {
                return 1f;
            }
            float omega = 9.8f;
            float damping = 6.1f;
            return 1f - Mathf.Exp(-damping * t) *
                (Mathf.Cos(omega * t) + (damping / omega) * Mathf.Sin(omega * t));
        }
    }

    public enum InterviewerMood
    {
        Neutral,
        Approving,
        Curious,
        Skeptical,
        Alarmed,
        Displeased
    }

    public sealed class InterviewerReaction : MonoBehaviour
    {
        public InterviewerMood Mood = InterviewerMood.Neutral;
        public RectTransform Puppet;
        public RectTransform Badge;
        public CanvasGroup BadgeGroup;
        public CanvasGroup AuraGroup;
        public RectTransform Burst;
        public CanvasGroup BurstGroup;

        private Vector2 basePosition;
        private Vector3 baseScale = Vector3.one;
        private Vector3 baseEuler;
        private Vector2 badgeBasePosition;
        private Vector3 badgeBaseScale = Vector3.one;
        private Vector3 burstBaseScale = Vector3.one;
        private Vector3 burstBaseEuler;
        private float elapsed;
        private float duration;
        private bool bound;
        private bool stageMode;

        public void Bind(
            RectTransform puppet,
            RectTransform badge,
            CanvasGroup badgeGroup,
            CanvasGroup auraGroup,
            InterviewerMood mood)
        {
            Puppet = puppet;
            Badge = badge;
            BadgeGroup = badgeGroup;
            AuraGroup = auraGroup;
            Mood = mood;
            basePosition = puppet.anchoredPosition;
            baseScale = puppet.localScale;
            baseEuler = puppet.localEulerAngles;
            badgeBasePosition = badge != null ? badge.anchoredPosition : Vector2.zero;
            badgeBaseScale = badge.localScale;
            duration = UiSettings.Pace(mood == InterviewerMood.Alarmed || mood == InterviewerMood.Displeased
                ? 1.42f
                : mood == InterviewerMood.Curious || mood == InterviewerMood.Skeptical
                    ? 1.34f
                    : 1.22f);
            badgeGroup.alpha = 0f;
            auraGroup.alpha = 0f;
            bound = true;
        }

        public void BindStage(
            RectTransform puppet,
            RectTransform badge,
            CanvasGroup badgeGroup,
            CanvasGroup auraGroup,
            RectTransform burst,
            CanvasGroup burstGroup,
            InterviewerMood mood)
        {
            Puppet = puppet;
            Badge = badge;
            BadgeGroup = badgeGroup;
            AuraGroup = auraGroup;
            Burst = burst;
            BurstGroup = burstGroup;
            Mood = mood;
            basePosition = puppet.anchoredPosition;
            baseScale = puppet.localScale;
            baseEuler = puppet.localEulerAngles;
            badgeBasePosition = badge != null ? badge.anchoredPosition : Vector2.zero;
            badgeBaseScale = badge != null ? badge.localScale : Vector3.one;
            burstBaseScale = burst != null ? burst.localScale : Vector3.one;
            burstBaseEuler = burst != null ? burst.localEulerAngles : Vector3.zero;
            duration = UiSettings.Pace(mood == InterviewerMood.Alarmed || mood == InterviewerMood.Displeased
                ? 1.78f
                : mood == InterviewerMood.Curious || mood == InterviewerMood.Skeptical
                    ? 1.64f
                    : 1.48f);
            if (badgeGroup != null)
            {
                badgeGroup.alpha = 0f;
            }
            if (auraGroup != null)
            {
                auraGroup.alpha = 0f;
            }
            if (burstGroup != null)
            {
                burstGroup.alpha = 0f;
            }
            stageMode = true;
            bound = true;
            PlayMoodCue(mood);
        }

        private void Update()
        {
            if (!bound || Puppet == null)
            {
                return;
            }

            float dt = Mathf.Min(0.08f, Time.unscaledDeltaTime);
            if (Mood == InterviewerMood.Neutral)
            {
                ApplyIdleMotion();
                return;
            }

            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float motion = Mathf.Lerp(0.45f, 1.14f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            float amplitude = (stageMode ? 1f : 0.72f) * motion;
            float idlePhase = Time.unscaledTime * (stageMode ? 1.32f : 1.68f);
            float breath = Mathf.Sin(idlePhase) * 0.76f + Mathf.Sin(idlePhase * 1.91f + 0.4f) * 0.24f;
            float sway = Mathf.Sin(Time.unscaledTime * 0.67f + 0.8f) * 0.76f +
                         Mathf.Sin(Time.unscaledTime * 1.13f + 2.1f) * 0.24f;
            float dx = (stageMode ? sway * 1.8f : 0f) * motion;
            float dy = breath * (stageMode ? 2.6f : 1.2f) * motion;
            float angle = sway * (stageMode ? 0.42f : 0.28f) * motion;
            float scaleX = 1f + (stageMode ? breath * 0.0055f : breath * 0.003f);
            float scaleY = 1f + (stageMode ? breath * 0.0075f : breath * 0.004f);
            float appearCurve = Smooth01((t - 0.025f) / 0.095f);
            float holdCurve = 1f - Smooth01((t - 0.72f) / 0.27f);
            float apply = EaseOutCubic(appearCurve) * holdCurve;
            float follow = Mathf.Sin(t * Mathf.PI * 2f) * Mathf.Pow(Mathf.Clamp01(1f - t), 1.8f);

            switch (Mood)
            {
                case InterviewerMood.Approving:
                    float nodOne = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.10f) / 0.21f)) * holdCurve;
                    float nodTwo = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.35f) / 0.18f)) * holdCurve;
                    dx += (0.8f * follow + 1.1f * nodTwo) * amplitude;
                    dy += (-6.6f * apply - 7.4f * nodOne - 3.8f * nodTwo) * amplitude;
                    angle += (Mathf.Sin(t * Mathf.PI * 2f) * 0.72f * holdCurve + 0.55f * nodTwo) * amplitude;
                    scaleX += (0.011f * apply + 0.012f * nodOne) * motion;
                    scaleY += (0.019f * apply - 0.014f * nodOne - 0.006f * nodTwo) * motion;
                    break;
                case InterviewerMood.Curious:
                    float peek = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.27f) / 0.38f)) * holdCurve;
                    dx += (-11.5f * apply + 3.8f * peek - 1.2f * follow) * amplitude;
                    dy += (-12f * apply - 4.2f * peek) * amplitude;
                    angle += (4.5f * apply - 1.9f * peek + 0.45f * follow) * amplitude;
                    scaleX += (0.028f * apply + 0.014f * peek) * motion;
                    scaleY += (0.025f * apply - 0.005f * peek) * motion;
                    break;
                case InterviewerMood.Skeptical:
                    float scan = Mathf.Sin(t * Mathf.PI * 6f) * holdCurve * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.82f));
                    dx += (9.2f * apply + 0.7f * follow + 1.4f * scan) * amplitude;
                    dy += (5.8f * apply - 1.2f * scan) * amplitude;
                    angle += (-5.2f * apply + 1.05f * scan) * amplitude;
                    scaleX -= (0.018f * apply + 0.004f * Mathf.Abs(scan)) * motion;
                    scaleY += (0.010f * apply + 0.003f * Mathf.Abs(scan)) * motion;
                    break;
                case InterviewerMood.Alarmed:
                    float recoilOvershoot = apply * (1f + 0.085f * Mathf.Sin(t * Mathf.PI * 2f) * holdCurve);
                    float dampedShake = Mathf.Sin(t * Mathf.PI * 12f) * Mathf.Exp(-5.6f * t) * appearCurve * holdCurve;
                    float brace = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.025f) / 0.16f)) * holdCurve;
                    dx += (5.2f * dampedShake + 0.9f * follow) * amplitude;
                    dy += (25f * recoilOvershoot - 3.2f * brace) * amplitude;
                    angle += (3.3f * dampedShake - 0.55f * follow) * amplitude;
                    scaleX += (0.034f * apply - 0.009f * brace) * motion;
                    scaleY += (0.039f * apply - 0.012f * brace) * motion;
                    break;
                case InterviewerMood.Displeased:
                    float pressure = apply * (1f + 0.04f * Mathf.Sin(t * Mathf.PI * 2f) * holdCurve);
                    float heavyShake = Mathf.Sin(t * Mathf.PI * 4.6f) * Mathf.Exp(-3.0f * t) * appearCurve * holdCurve;
                    float drop = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.12f) / 0.25f)) * holdCurve;
                    dx += (3.3f * heavyShake + 0.6f * follow) * amplitude;
                    dy += (-12.5f * pressure - 4.4f * drop) * amplitude;
                    angle += (-1.9f * pressure + 1.25f * heavyShake) * amplitude;
                    scaleX -= (0.012f * pressure + 0.004f * drop) * motion;
                    scaleY -= (0.026f * pressure + 0.008f * drop) * motion;
                    break;
            }

            Puppet.anchoredPosition = basePosition + new Vector2(dx, dy);
            Puppet.localScale = Vector3.Scale(baseScale, new Vector3(scaleX, scaleY, 1f));
            Puppet.localEulerAngles = baseEuler + new Vector3(0f, 0f, angle);

            if (BadgeGroup != null)
            {
                float appear = Smooth01((t - 0.065f) / 0.14f);
                float leave = 1f - Smooth01((t - 0.73f) / 0.20f);
                BadgeGroup.alpha = Mathf.Clamp01(appear * leave);
                if (Badge != null)
                {
                    float settle = 1f - Smooth01((t - 0.16f) / 0.2f);
                    float pop = 0.72f + 0.28f * EaseOutBack(appear) + 0.015f * Mathf.Sin(t * Mathf.PI * 3f) * settle;
                    Badge.localScale = badgeBaseScale * pop;
                    float slide = EaseOutCubic(appear);
                    Badge.anchoredPosition = badgeBasePosition + new Vector2(
                        -24f * (1f - slide) * motion,
                        -4f * (1f - slide) * motion);
                }
            }
            if (AuraGroup != null)
            {
                float strength = Mood == InterviewerMood.Alarmed || Mood == InterviewerMood.Displeased ? 0.72f : 0.52f;
                float auraPulse = 0.88f + 0.12f * Mathf.Sin(t * Mathf.PI * 3f) * holdCurve;
                AuraGroup.alpha = strength * Mathf.Pow(Mathf.Clamp01(apply), 0.72f) * auraPulse;
            }
            if (BurstGroup != null && Burst != null)
            {
                float burstIn = Smooth01((t - 0.015f) / 0.10f);
                float burstOut = 1f - Smooth01((t - 0.50f) / 0.34f);
                BurstGroup.alpha = Mathf.Clamp01(burstIn * burstOut) * (stageMode ? 0.86f : 0.68f);
                Burst.localScale = burstBaseScale * (0.78f + 0.26f * EaseOutBack(burstIn) + 0.032f * follow * motion);
                float spinAmount = Mood == InterviewerMood.Alarmed || Mood == InterviewerMood.Displeased ? 4.1f : 1.8f;
                float spin = spinAmount * Mathf.Sin(t * Mathf.PI * 2f) * holdCurve;
                Burst.localEulerAngles = burstBaseEuler + new Vector3(0f, 0f, spin);
            }

            if (t >= 1f)
            {
                Mood = InterviewerMood.Neutral;
                ApplyIdleMotion();
                if (BadgeGroup != null)
                {
                    BadgeGroup.alpha = 0f;
                }
                if (Badge != null)
                {
                    Badge.anchoredPosition = badgeBasePosition;
                    Badge.localScale = badgeBaseScale;
                }
                if (AuraGroup != null)
                {
                    AuraGroup.alpha = 0f;
                }
                if (BurstGroup != null)
                {
                    BurstGroup.alpha = 0f;
                }
                if (Burst != null)
                {
                    Burst.localScale = burstBaseScale;
                    Burst.localEulerAngles = burstBaseEuler;
                }
            }
        }

        private void ApplyIdleMotion()
        {
            if (Puppet == null)
            {
                return;
            }
            float motion = Mathf.Lerp(0.45f, 1.14f, Mathf.InverseLerp(0.5f, 1.2f, UiSettings.MotionScale));
            float phase = Time.unscaledTime * (stageMode ? 1.32f : 1.68f);
            float breath = Mathf.Sin(phase) * 0.76f + Mathf.Sin(phase * 1.91f + 0.4f) * 0.24f;
            float sway = Mathf.Sin(Time.unscaledTime * 0.67f + 0.8f) * 0.76f +
                         Mathf.Sin(Time.unscaledTime * 1.13f + 2.1f) * 0.24f;
            Puppet.anchoredPosition = basePosition + new Vector2(
                stageMode ? sway * 1.8f * motion : 0f,
                breath * (stageMode ? 2.6f : 1.2f) * motion);
            Puppet.localScale = Vector3.Scale(baseScale, new Vector3(
                stageMode ? 1f + breath * 0.0055f * motion : 1f + breath * 0.003f * motion,
                stageMode ? 1f + breath * 0.0075f * motion : 1f + breath * 0.004f * motion,
                1f));
            Puppet.localEulerAngles = baseEuler + new Vector3(0f, 0f, sway * (stageMode ? 0.42f : 0.28f) * motion);
        }

        private static void PlayMoodCue(InterviewerMood mood)
        {
            switch (mood)
            {
                case InterviewerMood.Approving:
                    UiAudioBus.Play(UiSoundCue.ReactionApproving);
                    break;
                case InterviewerMood.Curious:
                    UiAudioBus.Play(UiSoundCue.ReactionCurious);
                    break;
                case InterviewerMood.Skeptical:
                    UiAudioBus.Play(UiSoundCue.ReactionSkeptical);
                    break;
                case InterviewerMood.Alarmed:
                    UiAudioBus.Play(UiSoundCue.ReactionAlarmed);
                    break;
                case InterviewerMood.Displeased:
                    UiAudioBus.Play(UiSoundCue.ReactionDispleased);
                    break;
            }
        }

        private static float EaseOutCubic(float value)
        {
            float t = Mathf.Clamp01(value);
            return 1f - Mathf.Pow(1f - t, 3f);
        }

        private static float Smooth01(float value)
        {
            float t = Mathf.Clamp01(value);
            return t * t * (3f - 2f * t);
        }

        private static float EaseOutBack(float value)
        {
            float t = Mathf.Clamp01(value);
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
