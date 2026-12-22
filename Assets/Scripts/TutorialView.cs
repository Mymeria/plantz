using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Coordenadas del lienzo en unidades de diseño, con origen abajo a la izquierda.
internal sealed class TutorialView
{
    private readonly RectTransform canvas, root, card, arrow, replay, skip, next;
    private readonly Image portrait, center;
    private readonly RectTransform fallback;
    private readonly Sprite character;
    private readonly Image[] shade = new Image[4];
    private readonly Text message, heading, nextLabel;
    private readonly Vector3[] corners = new Vector3[4];
    private readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    private readonly Sprite round = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
    private readonly Sprite circle = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
    private static readonly Color Ink = new Color32(26, 63, 49, 255);
    private static readonly Color Gold = new Color32(255, 205, 76, 255);
    private static readonly Color Cream = new Color32(255, 250, 225, 255);
    private float Width => canvas.rect.width;
    private float Height => canvas.rect.height;

    public TutorialView(Transform parent, Sprite character, Sprite bubble, Sprite pointer, Sprite advance,
        UnityAction onNext, UnityAction onSkip, UnityAction onReplay)
    {
        this.character = character;
        canvas = Node(parent, "Tutorial UI");
        var c = canvas.gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31000;
        var scaler = c.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        c.gameObject.AddComponent<GraphicRaycaster>();
        root = Node(canvas, "Guía");
        for (int i = 0; i < 4; i++) shade[i] = Box(root, "Sombra", Color.clear, true);
        center = Box(root, "Bloqueo del mundo", Color.clear, true);
        arrow = Node(root, "Flecha");
        arrow.pivot = new Vector2(.5f,.5f);
        arrow.sizeDelta = new Vector2(76,76);
        if (pointer != null) Art(arrow, "Indicador", pointer, Color.white, 0, 0, 76, 76);
        else
        {
            Art(arrow, "Tallo", round, Gold, 28, 24, 20, 47);
            Art(arrow, "Punta", round, Gold, 6, 27, 41, 15).localRotation = Quaternion.Euler(0,0,-40);
            Art(arrow, "Punta", round, Gold, 39, 1, 41, 15).localRotation = Quaternion.Euler(0,0,40);
        }

        card = Node(root, "Conversación");
        Art(card, "Borde", round, Ink, 151, 0, 635, 204);
        Art(card, "Globo", bubble != null ? bubble : round, bubble != null ? Color.white : Cream, 156, 5, 625, 194);
        fallback = Node(card, "Jardinera provisional");
        Place(fallback, 0, 0, 180, 210);
        Gardener();
        portrait = Box(card, "Personaje", Color.white);
        portrait.preserveAspect = true;
        Place(portrait.rectTransform, 0, 0, 184, 244);
        heading = Label(card, "Nombre", 22, Ink, 196, 148, 552, 40);
        message = Label(card, "Diálogo", 27, Ink, 196, 55, 555, 94);
        message.fontStyle = FontStyle.Normal;
        message.resizeTextForBestFit = true;
        message.resizeTextMinSize = 15;
        message.resizeTextMaxSize = 27;
        next = Action(card, "Continuar", onNext, Gold, Ink, advance);
        Place(next, 553, 12, 199, 45);
        nextLabel = next.GetComponentInChildren<Text>();
        skip = Action(root, "Omitir tutorial", onSkip, Ink, Cream);
        replay = Action(canvas, "Repetir tutorial", onReplay, Ink, Cream);
        Show(false);
        Replay(false);
    }

    private void Gardener()
    {
        Color hair = new Color32(120, 58, 33, 255), skin = new Color32(255, 191, 137, 255);
        Color leaf = new Color32(64, 141, 85, 255);
        Art(fallback,"Trenza",circle,hair,12,22,145,153);
        Art(fallback,"Camisa",round,leaf,32,0,116,72);
        Art(fallback,"Peto",round,Ink,54,0,72,57);
        Art(fallback,"Cara",circle,skin,29,44,123,122);
        for (int i=0; i<2; i++)
        {
            Art(fallback,"Ojo",circle,Ink,63+i*47,98,12,17);
            Art(fallback,"Mejilla",circle,new Color32(245,137,105,255),50+i*66,86,19,10);
            Art(fallback,"Botón",circle,Gold,61+i*45,33,12,12);
        }
        Art(fallback,"Sonrisa",circle,hair,80,77,24,17);
        Art(fallback,"Labio",circle,skin,79,84,26,14);
        Art(fallback,"Sombrero",circle,Gold,33,113,114,91);
        Art(fallback,"Cinta",round,leaf,35,147,110,14);
        Art(fallback,"Ala",round,Gold,0,132,180,21);
        Art(fallback,"Hoja",circle,leaf,110,160,23,38).localRotation = Quaternion.Euler(0,0,-38);
    }

    public void Show(bool visible) => root.gameObject.SetActive(visible);
    public void Replay(bool visible)
    {
        if (replay.gameObject.activeSelf != visible) replay.gameObject.SetActive(visible);
        if (visible) Place(replay, Width - 280, Height - 90, 245, 58);
    }

    public void Display(GardenTutorial.Step step, string name, int index, int count, bool applying, bool world)
    {
        heading.text = $"{name}    •    {index+1}/{count}    {step.titulo}";
        message.text = applying && !string.IsNullOrEmpty(step.alSeleccionar) ? step.alSeleccionar : step.texto;
        portrait.sprite = step.expresion != null ? step.expresion : character;
        portrait.enabled = portrait.sprite != null;
        fallback.gameObject.SetActive(!portrait.enabled);
        next.gameObject.SetActive(step.objetivo == GardenTutorial.Goal.Dialogo);
        nextLabel.text = index == count-1 ? "Finalizar" : "Continuar";
        foreach (var panel in shade)
            panel.color = new Color(0.025f,0.075f,0.055f,step.oscurecer ? (world ? 0.28f : 0.56f) : 0f);
    }

    public bool OverPanel(Vector2 pos) =>
        RectTransformUtility.RectangleContainsScreenPoint(card, pos) ||
        RectTransformUtility.RectangleContainsScreenPoint(skip, pos);

    public void Layout(GardenTutorial.Step step, bool world, Vector3 target, Camera camera, Button highlighted)
    {
        float w = Width, h = Height;
        Place(root, 0, 0, w, h);
        Place(skip, step.objetivo == GardenTutorial.Goal.CerrarFicha ? 36 : w-265, h-83, 230, 53);
        Vector2 point = new Vector2(w/2,h/2), size = Vector2.zero;
        bool button = !world && highlighted != null && step.objetivo != GardenTutorial.Goal.Dialogo;
        if (button)
        {
            RectTransform rt = (RectTransform)highlighted.transform;
            rt.GetWorldCorners(corners);
            var owner = rt.GetComponentInParent<Canvas>().rootCanvas;
            Camera ui = owner.renderMode == RenderMode.ScreenSpaceOverlay ? null : owner.worldCamera;
            Vector2 a = Local(RectTransformUtility.WorldToScreenPoint(ui,corners[0]));
            Vector2 b = Local(RectTransformUtility.WorldToScreenPoint(ui,corners[2]));
            point = (a+b)*0.5f;
            size = new Vector2(Mathf.Abs(b.x-a.x), Mathf.Abs(b.y-a.y));
        }
        else if (world)
        {
            point = Local(camera.WorldToScreenPoint(target));
            size = Vector2.one * (step.objetivo == GardenTutorial.Goal.Sembrar ? 260 : 125);
        }
        point.x = Mathf.Clamp(point.x,0,w);
        point.y = Mathf.Clamp(point.y,0,h);
        float l = Mathf.Max(0,point.x-size.x/2), r = Mathf.Min(w,point.x+size.x/2);
        float btm = Mathf.Max(0,point.y-size.y/2), top = Mathf.Min(h,point.y+size.y/2);
        Place(shade[0].rectTransform,0,0,w,btm);
        Place(shade[1].rectTransform,0,top,w,h-top);
        Place(shade[2].rectTransform,0,btm,l,top-btm);
        Place(shade[3].rectTransform,r,btm,w-r,top-btm);
        center.raycastTarget = !button;
        Place(center.rectTransform,l,btm,r-l,top-btm);
        arrow.gameObject.SetActive(step.flecha && (button || world));
        float bob = 8*Mathf.Sin(Time.unscaledTime*5);
        bool down = top < h-100;
        arrow.anchoredPosition = new Vector2(Mathf.Clamp(point.x,38,w-38),down ? top+48+bob : btm-48-bob);
        arrow.localRotation = Quaternion.Euler(0,0,down ? 0 : 180);
        Place(card,36,(world || button) && point.y < h/2 ? h-265 : 42,786,216);
    }

    private Vector2 Local(Vector2 screen) => new Vector2(screen.x*Width/Screen.width,screen.y*Height/Screen.height);

    private static RectTransform Node(Transform parent,string name)
    {
        var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        rect.SetParent(parent,false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        return rect;
    }
    private static void Place(RectTransform rect,float x,float y,float w,float h)
    {
        rect.anchoredPosition = new Vector2(x,y);
        rect.sizeDelta = new Vector2(w,h);
    }
    private static Image Box(Transform parent,string name,Color color,bool block=false)
    {
        Image img = Node(parent,name).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = block;
        return img;
    }
    private RectTransform Art(Transform parent,string name,Sprite sprite,Color color,float x,float y,float w,float h)
    {
        var img = Box(parent,name,color);
        img.sprite = sprite;
        if (sprite == round) img.type = Image.Type.Sliced;
        Place(img.rectTransform,x,y,w,h);
        return img.rectTransform;
    }
    private Text Label(Transform parent,string name,int size,Color color,float x,float y,float w,float h)
    {
        var label = Node(parent,name).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.color = color;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        Place(label.rectTransform,x,y,w,h);
        return label;
    }
    private RectTransform Action(Transform parent,string caption,UnityAction callback,Color bg,Color fg,Sprite sprite=null)
    {
        var rt = Art(parent,caption,sprite != null ? sprite : round,sprite != null ? Color.white : bg,0,0,0,0);
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = rt.GetComponent<Image>();
        button.targetGraphic.raycastTarget = true;
        button.onClick.AddListener(callback);
        var label = Label(rt,caption,22,fg,0,0,0,0);
        label.alignment = TextAnchor.MiddleCenter;
        label.rectTransform.anchorMax = Vector2.one;
        label.text = caption;
        return rt;
    }
}
