using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Los fondos comparten la misma retícula de 1200 x 720, con origen arriba a la izquierda.
internal sealed class NotebookView
{
    private readonly RectTransform book;
    private readonly TMP_FontAsset font;
    private static readonly Color Ink = new Color32(72, 48, 33, 255);
    public static readonly Color Forest = new Color32(40, 85, 54, 255);

    public NotebookView(GameObject panel, Texture2D paper, Button close, TMP_FontAsset face)
    {
        font = TMP_Settings.defaultFontAsset != null ? TMP_Settings.defaultFontAsset : face;
        var canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1290, 785);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvas.sortingOrder = 15;

        // Conserva los controles originales y sus listeners, incluida la referencia del tutorial.
        foreach (Transform child in panel.transform) child.gameObject.SetActive(false);
        Image shade = panel.GetComponent<Image>();
        if (shade == null)
        {
            shade = Node<Image>(panel.transform, "Sombra");
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;
        }
        shade.sprite = null;
        shade.color = new Color32(18, 31, 23, 157);
        shade.raycastTarget = true;

        var pages = Node<RawImage>(panel.transform, "Cuaderno");
        pages.texture = paper;
        book = pages.rectTransform;
        book.anchorMin = book.anchorMax = book.pivot = new Vector2(.5f, .5f);
        book.anchoredPosition = Vector2.zero;
        book.sizeDelta = new Vector2(1200, 720);
        Control(close, 1106, 37, 72, 69);
        foreach (Transform child in close.transform) child.gameObject.SetActive(false);
    }

    private static T Node<T>(Transform parent, string name) where T : Graphic
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj.AddComponent<T>();
    }

    private void Position(RectTransform rt, float x, float y, float w, float h)
    {
        rt.SetParent(book, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(.5f, .5f);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition3D = new Vector3(x + w/2, -y - h/2, 0);
        rt.gameObject.SetActive(true);
    }

    private void Control(Button button, float x, float y, float w, float h)
    {
        Position((RectTransform)button.transform, x,y,w,h);
        var graphic = button.GetComponent<Image>();
        graphic.sprite = null;
        graphic.type = Image.Type.Simple;
        graphic.color = Color.white;
        graphic.raycastTarget = true;
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.ColorTint;
        var colors = ColorBlock.defaultColorBlock;
        colors.normalColor = colors.selectedColor = Color.clear;
        colors.highlightedColor = new Color(1, .95f, .7f, .16f);
        colors.pressedColor = new Color(.15f, .08f, .02f, .25f);
        colors.fadeDuration = .08f;
        button.colors = colors;
        graphic.canvasRenderer.SetColor(Color.clear);
    }

    public void PauseAction(Button button, int y, string caption)
    {
        Control(button, 687, y, 376, 76);
        foreach (Transform child in button.transform) child.gameObject.SetActive(false);
        Field(null, 694, y, 362, 70, 29, FontStyles.Bold, Color.white).text = caption;
    }

    public void PauseVolume(Slider slider)
    {
        Position((RectTransform)slider.transform, 692, 207, 273, 45);
        slider.fillRect.GetComponent<Image>().color = Forest;
        slider.handleRect.sizeDelta = new Vector2(28, 0);
        slider.targetGraphic.color = new Color32(185, 97, 46, 255);
        var percent = Field(null, 972, 205, 100, 49, 26, FontStyles.Bold, Forest);
        void Display(float value) => percent.text = $"{Mathf.RoundToInt(value * 100f)}%";
        Display(slider.value);
        slider.onValueChanged.AddListener(Display);
    }

    public void Sell(Button button)
    {
        Control(button, 710, 482, 330, 78);
        foreach (Transform child in button.transform) child.gameObject.SetActive(false);
        var caption = Field(null, 720, 484, 310, 70, 31, FontStyles.Bold, Color.white);
        caption.text = "Vender todo";
    }

    public TMP_Text Field(TMP_Text label, int x, int y, int w, int h, int size,
        FontStyles style = FontStyles.Normal, Color? color = null)
    {
        if (label == null) label = Node<TextMeshProUGUI>(book, "Dato");
        Position(label.rectTransform, x,y,w,h);
        label.font = font;
        label.fontSharedMaterial = font.material;
        label.fontStyle = style;
        label.color = color ?? Ink;
        label.alignment = TextAlignmentOptions.Center;
        label.margin = Vector4.zero;
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Min(17, size);
        label.fontSizeMax = size;
        label.fontSize = size;
        label.raycastTarget = false;
        label.richText = true;
        label.textWrappingMode = TextWrappingModes.Normal;
        return label;
    }

    public Image Illustration()
    {
        var image = Node<Image>(book, "Ilustración de la planta");
        Position(image.rectTransform, 100, 184, 450, 256);
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    public Image Meter(string name, int y, Color color)
    {
        var track = Node<Image>(book, name);
        Position(track.rectTransform, 680, y, 390, 13);
        track.color = new Color32(224, 201, 158, 255);
        var fill = Node<Image>(track.transform, "Nivel");
        fill.color = color;
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.sizeDelta = Vector2.zero;
        return fill;
    }
}
